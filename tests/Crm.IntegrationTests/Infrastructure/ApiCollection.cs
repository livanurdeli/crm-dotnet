using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Crm.IntegrationTests.Infrastructure;

// Tüm integration testleri TEK uygulama + TEK veritabanı konteynerini paylaşır (başlatmak ~3-5 sn; her test için değil).
// Aynı koleksiyondaki testler sırayla çalışır. Testler birbirinin verisine bağımlı değil: her test kendi kayıtlarını oluşturur.
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<CrmApiFactory>
{
    public const string Name = "api";
}

public abstract class ApiTestBase(CrmApiFactory factory)
{
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly Dictionary<string, string> _tokens = [];

    protected CrmApiFactory Factory { get; } = factory;
    protected TestUsers Users => Factory.Users;

    protected async Task<HttpClient> As(TestUser user)
    {
        if (!_tokens.TryGetValue(user.Email, out var token))
        {
            var response = await Factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = user.Email, password = CrmApiFactory.Password });
            response.EnsureSuccessStatusCode();
            token = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
            _tokens[user.Email] = token;
        }
        return Factory.ClientFor(token);
    }

    protected static async Task<JsonElement> ReadJson(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Json);

    // Benzersiz değerler: testler aynı veritabanını paylaştığı için vergi no / ad çakışmasın
    private static int _seq = Random.Shared.Next(100_000, 900_000);
    protected static string UniqueTaxNumber() => "9" + Interlocked.Increment(ref _seq).ToString("000000000");

    protected async Task<int> CreateCompany(HttpClient client, string? name = null)
    {
        var response = await client.PostAsJsonAsync("/api/companies",
            new { name = name ?? $"Test Firma {Guid.NewGuid():N}"[..20], taxNumber = UniqueTaxNumber() });
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        return (await ReadJson(response)).GetProperty("id").GetInt32();
    }

    protected async Task<JsonElement> CreateDeal(HttpClient client, int companyId, decimal amount = 1000)
    {
        var response = await client.PostAsJsonAsync("/api/deals",
            new { companyId, title = "Test fırsatı", amount, currency = "TRY" });
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        return await ReadJson(response);
    }
}
