using Crm.Application.Auth;
using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Security;
using Crm.Application.Users;
using Crm.Application.Common.Email;
using Crm.Infrastructure.Auditing;
using Crm.Infrastructure.BackgroundJobs;
using Crm.Infrastructure.Email;
using Crm.Infrastructure.Identity;
using Crm.Infrastructure.Outbox;
using Crm.Infrastructure.Reporting;
using Crm.Application.Dashboard;
using Crm.Application.Quotes;
using Crm.Infrastructure.Quotes;
using Crm.Application.Common.Files;
using Crm.Application.Common.Jobs;
using Crm.Application.Common.Spreadsheets;
using Crm.Infrastructure.Files;
using Crm.Infrastructure.Health;
using Crm.Infrastructure.Spreadsheets;
using Crm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Crm.Infrastructure;

// Infrastructure servislerini tek çağrıyla kaydeder: Program.cs'te builder.Services.AddInfrastructure(...).
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        // ---------- Veritabanı ----------
        // Connection string şifre içerdiği için appsettings'e DEĞİL User Secrets'a konur (bkz. README).
        var connectionString = configuration.GetConnectionString("Crm")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:Crm bulunamadı. README'deki 'dotnet user-secrets set' adımını uygula.");

        // AddDbContext varsayılan olarak Scoped: her HTTP isteği kendi DbContext'ini alır, istek bitince atılır.
        services.AddSingleton<DomainEventsToOutboxInterceptor>();
        services.AddScoped<AuditInterceptor>();         // Scoped: mevcut kullanıcıyı (ICurrentUser) kullanıyor
        services.AddScoped<DashboardCacheInvalidationInterceptor>();
        services.AddDbContext<CrmDbContext>((sp, options) =>
        {
            options.UseNpgsql(connectionString, npgsql =>
                // Birden fazla koleksiyon yükleyen sorgular (firma detayı: kişiler + fırsatlar) tek SQL olsun.
                // Bilinçli seçim; büyük koleksiyonlarda sorgu bazında AsSplitQuery() ile ayrılabilir.
                npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SingleQuery));

            // SaveChanges'e araya giren sınıflar (interceptor): audit + soft delete, domain event → outbox
            // Sıra: önce audit (soft delete'i UPDATE'e çevirir), sonra outbox.
            options.AddInterceptors(
                sp.GetRequiredService<AuditInterceptor>(),
                sp.GetRequiredService<DomainEventsToOutboxInterceptor>(),
                sp.GetRequiredService<DashboardCacheInvalidationInterceptor>());

            if (environment.IsDevelopment())
            {
                // Logda SQL parametrelerinin GERÇEK değerlerini gösterir; hassas veri içerebileceği için sadece geliştirmede.
                options.EnableSensitiveDataLogging();
                options.EnableDetailedErrors();
            }
        });
        // Application IAppDbContext ister; aynı Scoped CrmDbContext örneğini ver (iki ayrı örnek olmasın)
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<CrmDbContext>());

        // ---------- Identity ----------
        // AddIdentityCore: sadece kullanıcı/şifre/rol altyapısı (cookie oturumu YOK; kimlik JWT ile taşınacak).
        services.AddIdentityCore<AppUser>(options =>
            {
                // Şifre politikası
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;

                // Hesap kilitleme: 5 hatalı denemede 15 dakika kilit (kaba kuvvet / brute force saldırısına karşı)
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.AllowedForNewUsers = true;

                options.User.RequireUniqueEmail = true;
            })
            .AddRoles<IdentityRole<int>>()
            .AddEntityFrameworkStores<CrmDbContext>()      // Kullanıcı ve rolleri bizim DbContext'imizde sakla
            .AddSignInManager()                            // CheckPasswordSignInAsync: şifre kontrolü + kilitleme sayacı
            .AddErrorDescriber<TurkishIdentityErrorDescriber>();

        // ---------- JWT ----------
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(o => o.Key.Length >= 32, "Jwt:Key en az 32 karakter olmalı (README'deki 'dotnet user-secrets set Jwt:Key' adımı).")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Issuer) && !string.IsNullOrWhiteSpace(o.Audience), "Jwt:Issuer ve Jwt:Audience zorunlu.")
            .ValidateOnStart();                            // Eksikse uygulama ilk istekte değil AÇILIRKEN hata versin

        // TimeProvider: "şu an"ı soyutlar; testte zamanı ileri sarıp token süresi dolmuş gibi deneyebiliriz.
        services.AddSingleton(TimeProvider.System);        // Durumsuz ve thread-safe → Singleton uygun
        services.AddSingleton<TokenService>();             // Sadece ayar ve saat tutar, durumsuz → Singleton

        // Scoped: hepsi Scoped olan DbContext/UserManager'ı kullanıyor
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IUserDirectory, UserDirectory>();

        // ---------- Cache (Adım 11) ----------
        // HybridCache: L1 = süreç belleği (IMemoryCache), L2 = IDistributedCache kayıtlıysa o (Redis).
        // Redis bağlantısı yoksa sadece L1 ile çalışır (tek sunucu / test için yeterli).
        var redis = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redis))
            services.AddStackExchangeRedisCache(o =>
            {
                o.Configuration = redis;
                o.InstanceName = "crm:";                    // Redis anahtar öneki: aynı Redis'i paylaşan uygulamalar karışmasın
            });
        services.AddHybridCache();
        services.AddScoped<IDashboardQueries, DashboardQueries>();

        // ---------- E-posta ve arka plan işleri (Adım 12) ----------
        services.AddOptions<EmailOptions>().Bind(configuration.GetSection(EmailOptions.SectionName));
        services.AddScoped<IEmailSender, SmtpEmailSender>();
        services.AddBackgroundJobs(configuration, connectionString);

        // ---------- Teklifler (Adım 13) ----------
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        services.AddOptions<CompanyInfoOptions>().Bind(configuration.GetSection(CompanyInfoOptions.SectionName));
        services.AddScoped<IQuoteNumberGenerator, QuoteNumberGenerator>();
        services.AddSingleton<IQuotePdfRenderer, QuotePdfRenderer>();

        // ---------- Excel, dosyalar, arka plan kuyruğu (Adım 14) ----------
        services.AddSingleton<ISpreadsheet, ClosedXmlSpreadsheet>();
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddScoped<IBackgroundJobs, HangfireBackgroundJobs>();

        // ---------- Sağlık kontrolleri (Adım 16) ----------
        services.AddInfrastructureHealthChecks(configuration);

        // ---------- Outbox (Adım 9) ----------
        // Domain event'leri arka planda handler'lara dağıtır. Testlerde kapatılabilir (Outbox:Enabled=false).
        if (configuration.GetValue("Outbox:Enabled", true))
            services.AddHostedService<OutboxProcessor>();

        return services;
    }
}
