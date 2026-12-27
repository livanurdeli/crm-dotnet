using Crm.Application.Common.Email;
using Crm.Application.Common.Security;
using Crm.Infrastructure.Identity;
using Crm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Crm.IntegrationTests.Infrastructure;

// Testlerin üzerinde koştuğu GERÇEK uygulama: aynı Program.cs, aynı middleware'ler, aynı DI, aynı EF sorguları.
// Farklar: veritabanı Docker'da geçici bir PostgreSQL (Testcontainers), e-posta sahte, Hangfire/rate limit kapalı.
//
// Neden InMemory/SQLite değil? Bu proje PostgreSQL'e özgü şeyler kullanıyor: xmin concurrency, jsonb, pg_trgm, filtreli
// unique index, ON CONFLICT, FOR UPDATE SKIP LOCKED. Sahte veritabanında bunların hiçbiri sınanmış olmaz.
public sealed class CrmApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Test.Crm2027!";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")   // Yayındakiyle aynı sürüm
        .Build();
    private readonly string _storage = Path.Combine(Path.GetTempPath(), "crm-tests-" + Guid.NewGuid().ToString("N"));

    public FakeEmailSender Email { get; } = new();
    public FaultInjector Faults { get; } = new();
    public TestUsers Users { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        // Ayarları ortam değişkeniyle veriyoruz: Program.cs bazı ayarları builder.Build()'den ÖNCE okuyor
        // (bağlantı dizesi, Hangfire), WebApplicationFactory'nin ConfigureAppConfiguration'ı ise o noktada henüz uygulanmamış olur.
        Environment.SetEnvironmentVariable("ConnectionStrings__Crm", _postgres.GetConnectionString());
        Environment.SetEnvironmentVariable("ConnectionStrings__Redis", "");          // Sadece bellek içi önbellek (L1)
        Environment.SetEnvironmentVariable("Jwt__Key", new string('t', 64));
        Environment.SetEnvironmentVariable("Hangfire__Enabled", "false");           // Arka plan işleri testte elle çağrılır
        Environment.SetEnvironmentVariable("RateLimiting__Enabled", "false");       // Testler saniyede onlarca kez giriş yapar
        Environment.SetEnvironmentVariable("Outbox__Enabled", "true");              // Teklif kabul → fırsat kazanıldı zinciri sınansın
        Environment.SetEnvironmentVariable("Storage__LocalPath", _storage);
        Environment.SetEnvironmentVariable("Serilog__MinimumLevel__Default", "Warning");

        // Şemayı oluştur: uygulamanın kendisi migration çalıştırmıyor (yayında bilinçli bir adım). Testte biz uyguluyoruz.
        var options = new DbContextOptionsBuilder<CrmDbContext>().UseNpgsql(_postgres.GetConnectionString()).Options;
        await using (var db = new CrmDbContext(options))
            await db.Database.MigrateAsync();

        Users = await TestUsers.CreateAsync(Services);     // Services ilk erişimde uygulamayı başlatır (roller seed edilir)
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IEmailSender>(Email);
            services.AddSingleton(Faults);
            // Mevcut DbContext yapılandırmasına bir interceptor EKLE (EF 9+): hata enjeksiyonu için
            services.ConfigureDbContext<CrmDbContext>((sp, o) => o.AddInterceptors(sp.GetRequiredService<FaultInjector>()));
        });
    }

    public HttpClient ClientFor(string token)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return client;
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        if (Directory.Exists(_storage))
            Directory.Delete(_storage, recursive: true);
    }
}

// Rol ve ekip ilişkisi olan kullanıcılar: admin, müdür, müdürün ekibindeki temsilci (Rep1), ekip dışı temsilci (Rep2)
public sealed record TestUsers(TestUser Admin, TestUser Manager, TestUser Rep1, TestUser Rep2)
{
    public static async Task<TestUsers> CreateAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        async Task<TestUser> Create(string email, string role, int? managerId = null)
        {
            var user = new AppUser { UserName = email, Email = email, FirstName = email.Split('@')[0], LastName = "Test", ManagerId = managerId };
            var result = await users.CreateAsync(user, CrmApiFactory.Password);
            if (!result.Succeeded)
                throw new InvalidOperationException(string.Join(", ", result.Errors.Select(e => e.Description)));
            await users.AddToRoleAsync(user, role);
            return new TestUser(user.Id, email);
        }

        var admin = await Create("admin@test.local", Roles.Admin);
        var manager = await Create("mudur@test.local", Roles.SalesManager);
        var rep1 = await Create("temsilci1@test.local", Roles.SalesRep, manager.Id);
        var rep2 = await Create("temsilci2@test.local", Roles.SalesRep);
        return new TestUsers(admin, manager, rep1, rep2);
    }
}

public sealed record TestUser(int Id, string Email);

public sealed class FakeEmailSender : IEmailSender
{
    private readonly List<EmailMessage> _sent = [];
    public IReadOnlyList<EmailMessage> Sent { get { lock (_sent) return _sent.ToList(); } }

    public Task SendAsync(EmailMessage message, CancellationToken ct)
    {
        lock (_sent) _sent.Add(message);
        return Task.CompletedTask;
    }
}
