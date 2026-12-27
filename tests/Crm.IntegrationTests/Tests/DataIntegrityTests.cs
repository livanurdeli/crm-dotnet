using System.Net;
using System.Net.Http.Json;
using Crm.Domain.Entities;
using Crm.Domain.Enums;
using Crm.Infrastructure.Persistence;
using Crm.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.IntegrationTests.Tests;

[Collection(ApiCollection.Name)]
public class DataIntegrityTests(CrmApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task ConcurrentUpdates_WithSameVersion_SecondGets409()
    {
        var rep = await As(Users.Rep1);
        var deal = await CreateDeal(rep, await CreateCompany(rep));
        var id = deal.GetProperty("id").GetInt32();
        var version = deal.GetProperty("version").GetUInt32();

        // İki kullanıcı aynı sürümü okuyup ikisi de kaydetmeye çalışıyor
        var first = await rep.PutAsJsonAsync($"/api/deals/{id}", new { title = "Birinci", amount = 2000, currency = "TRY", version });
        var second = await rep.PutAsJsonAsync($"/api/deals/{id}", new { title = "İkinci", amount = 3000, currency = "TRY", version });

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var current = await ReadJson(await rep.GetAsync($"/api/deals/{id}"));
        Assert.Equal("Birinci", current.GetProperty("title").GetString());     // İkincisi birincinin üzerine YAZMADI
    }

    [Fact]
    public async Task LeadConversion_WhenDealInsertFails_RollsBackCompanyAndContact()
    {
        var rep = await As(Users.Rep1);
        var companyName = $"Geri Alınacak {Guid.NewGuid():N}"[..30];
        var lead = await ReadJson(await rep.PostAsJsonAsync("/api/leads",
            new { firstName = "Ali", lastName = "Veli", email = "ali@ornek.com", companyName }));
        var leadId = lead.GetProperty("id").GetInt32();

        HttpResponseMessage response;
        using (Factory.Faults.FailWhenInserting<Deal>())     // Firma ve kişi eklendikten SONRA, fırsat eklenirken patla
            response = await rep.PostAsJsonAsync($"/api/leads/{leadId}/convert",
                new { taxNumber = UniqueTaxNumber(), deal = new { title = "Fırsat", amount = 5000 } });

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
        Assert.False(await db.Companies.IgnoreQueryFilters().AnyAsync(c => c.Name == companyName));   // Firma YOK
        Assert.False(await db.Contacts.IgnoreQueryFilters().AnyAsync(c => c.Email == "ali@ornek.com" && c.Company.Name == companyName));
        Assert.Equal(LeadStatus.New, (await db.Leads.SingleAsync(l => l.Id == leadId)).Status);       // Lead dönüşmedi

        // Hata kalkınca aynı lead dönüştürülebilir (yarım kalan bir şey engel olmuyor)
        var retry = await rep.PostAsJsonAsync($"/api/leads/{leadId}/convert",
            new { taxNumber = UniqueTaxNumber(), deal = new { title = "Fırsat", amount = 5000 } });
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
    }

    [Fact]
    public async Task SoftDeletedCompany_IsHidden_AndAdminCanRestore()
    {
        var rep = await As(Users.Rep1);
        var companyId = await CreateCompany(rep);

        Assert.Equal(HttpStatusCode.NoContent, (await rep.DeleteAsync($"/api/companies/{companyId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await rep.GetAsync($"/api/companies/{companyId}")).StatusCode);

        using (var scope = Factory.Services.CreateScope())
        {
            var row = await scope.ServiceProvider.GetRequiredService<CrmDbContext>().Companies.IgnoreQueryFilters()
                .SingleAsync(c => c.Id == companyId);
            Assert.True(row.IsDeleted);                          // Satır silinmedi, işaretlendi
            Assert.Equal(Users.Rep1.Id, row.DeletedBy);
        }

        var restore = await (await As(Users.Admin)).PostAsync($"/api/trash/companies/{companyId}/restore", null);
        Assert.True(restore.IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.OK, (await rep.GetAsync($"/api/companies/{companyId}")).StatusCode);
    }

    [Theory]
    [InlineData("/api/companies?pageSize=1000")]
    [InlineData("/api/companies?page=0")]
    [InlineData("/api/companies?sort=sifre")]
    [InlineData("/api/companies/feed?cursor=bozuk")]
    public async Task InvalidListQuery_Returns400(string url)
    {
        var response = await (await As(Users.Rep1)).GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
