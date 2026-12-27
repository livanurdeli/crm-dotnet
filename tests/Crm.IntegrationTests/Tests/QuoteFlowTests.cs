using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Crm.IntegrationTests.Infrastructure;

namespace Crm.IntegrationTests.Tests;

// Uçtan uca iş akışı: teklif oluştur → PDF → e-postayla gönder → kabul → (outbox) fırsat Kazanıldı
[Collection(ApiCollection.Name)]
public class QuoteFlowTests(CrmApiFactory factory) : ApiTestBase(factory)
{
    private static object Items => new[]
    {
        new { description = "Danışmanlık", quantity = 2.5m, unitPrice = 1000m, vatRate = 20m, discountRate = 10m },   // net 2.250
        new { description = "Eğitim", quantity = 1m, unitPrice = 500m, vatRate = 10m, discountRate = 0m }             // net 500
    };

    [Fact]
    public async Task FullFlow_AcceptedQuote_WinsTheDeal()
    {
        var rep = await As(Users.Rep1);
        var deal = await CreateDeal(rep, await CreateCompany(rep), amount: 1);
        var dealId = deal.GetProperty("id").GetInt32();

        var created = await rep.PostAsJsonAsync("/api/quotes", new { dealId, items = Items });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var quote = await ReadJson(created);
        var id = quote.GetProperty("id").GetInt32();
        Assert.Matches(@"^TKL-\d{4}-\d{4}$", quote.GetProperty("number").GetString());
        Assert.Equal(2750m, quote.GetProperty("netTotal").GetDecimal());
        Assert.Equal(500m, quote.GetProperty("vatTotal").GetDecimal());          // 450 + 50
        Assert.Equal(3250m, quote.GetProperty("grandTotal").GetDecimal());

        var pdf = await rep.GetAsync($"/api/quotes/{id}/pdf");
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString((await pdf.Content.ReadAsByteArrayAsync())[..4]));

        var send = await rep.PostAsJsonAsync($"/api/quotes/{id}/send", new { to = "musteri@ornek.com" });
        Assert.Equal(HttpStatusCode.OK, send.StatusCode);
        var mail = Assert.Single(Factory.Email.Sent, m => m.To == "musteri@ornek.com" && m.Subject.Contains(quote.GetProperty("number").GetString()!));
        var attachment = Assert.Single(mail.Attachments!);
        Assert.Equal("application/pdf", attachment.ContentType);

        var accept = await rep.PostAsync($"/api/quotes/{id}/accept", null);
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);

        // Fırsat, outbox işlemcisi olayı aldığında (≤ birkaç saniye) kazanılır: bekleyerek doğrula
        var won = await WaitUntil(async () =>
        {
            var d = await ReadJson(await rep.GetAsync($"/api/deals/{dealId}"));
            return d.GetProperty("stage").GetString() == "Won" ? d : (JsonElement?)null;
        }, TimeSpan.FromSeconds(20));
        Assert.Equal(2750m, won.GetProperty("amount").GetDecimal());               // Tutar teklifin net toplamı oldu
    }

    [Fact]
    public async Task SentQuote_CannotBeEditedOrDeleted()
    {
        var rep = await As(Users.Rep1);
        var deal = await CreateDeal(rep, await CreateCompany(rep));
        var quote = await ReadJson(await rep.PostAsJsonAsync("/api/quotes", new { dealId = deal.GetProperty("id").GetInt32(), items = Items }));
        var id = quote.GetProperty("id").GetInt32();
        await rep.PostAsJsonAsync($"/api/quotes/{id}/send", new { to = "a@ornek.com" });

        var update = await rep.PutAsJsonAsync($"/api/quotes/{id}",
            new { validUntil = "2099-01-01", items = Items, version = quote.GetProperty("version").GetUInt32() });
        var delete = await rep.DeleteAsync($"/api/quotes/{id}");

        Assert.True(update.StatusCode is HttpStatusCode.UnprocessableEntity or HttpStatusCode.Conflict);
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
    }

    [Fact]
    public async Task ParallelCreates_GetDistinctConsecutiveNumbers()
    {
        var rep = await As(Users.Rep1);
        var dealId = (await CreateDeal(rep, await CreateCompany(rep))).GetProperty("id").GetInt32();

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
            rep.PostAsJsonAsync("/api/quotes", new { dealId, items = Items })));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var numbers = (await Task.WhenAll(responses.Select(ReadJson))).Select(q => int.Parse(q.GetProperty("number").GetString()![^4..])).Order().ToList();
        Assert.Equal(numbers.Count, numbers.Distinct().Count());
        Assert.Equal(numbers[^1] - numbers[0], numbers.Count - 1);                // Boşluksuz
    }

    [Fact]
    public async Task OtherRep_CannotSeeQuote()
    {
        var rep1 = await As(Users.Rep1);
        var deal = await CreateDeal(rep1, await CreateCompany(rep1));
        var quote = await ReadJson(await rep1.PostAsJsonAsync("/api/quotes", new { dealId = deal.GetProperty("id").GetInt32(), items = Items }));

        var response = await (await As(Users.Rep2)).GetAsync($"/api/quotes/{quote.GetProperty("id").GetInt32()}/pdf");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static async Task<JsonElement> WaitUntil(Func<Task<JsonElement?>> probe, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            if (await probe() is { } value)
                return value;
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("Beklenen durum zaman aşımına kadar oluşmadı.");
            await Task.Delay(250);
        }
    }
}
