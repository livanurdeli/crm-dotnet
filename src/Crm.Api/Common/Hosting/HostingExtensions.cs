using System.Text.Json;
using Crm.Infrastructure.Health;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Crm.Api.Common.Hosting;

// Yayın ortamı ile ilgili ayarlar (Adım 16): reverse proxy arkasında çalışma ve sağlık kontrolü endpoint'leri.
public static class HostingExtensions
{
    // Nginx arkasında API isteği Nginx'ten alır: RemoteIpAddress = Nginx'in IP'si, şema = http.
    // Nginx gerçek değerleri X-Forwarded-For / X-Forwarded-Proto başlıklarına yazar; bu middleware onları geri koyar.
    // Neden önemli: (1) giriş rate limit'i IP başına → yoksa TÜM kullanıcılar tek IP gibi görünür ve birlikte kilitlenir,
    // (2) log'larda gerçek istemci IP'si, (3) HTTPS yönlendirmesi sonsuz döngüye girmez.
    // Sadece ReverseProxy:Enabled=true iken: proxy yokken bu başlıklara güvenmek, istemcinin IP'sini taklit etmesine izin verir.
    public static IServiceCollection AddReverseProxySupport(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
            // Varsayılan sadece localhost'taki proxy'ye güvenir. Docker ağında Nginx başka bir IP'de: o ağı tanımla.
            // ReverseProxy:KnownNetwork boşsa tüm kaynaklara güvenilir → API portu dışarıya KAPALI olmalı (sadece Nginx erişir).
            o.KnownIPNetworks.Clear();
            o.KnownProxies.Clear();
            if (configuration["ReverseProxy:KnownNetwork"] is { Length: > 0 } network)
                o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        });
        return services;
    }

    // Data Protection anahtarları: ASP.NET'in şifreleme anahtarları (Identity token'ları, antiforgery, cookie).
    // Varsayılan yer container'ın içi → container yeniden oluşunca anahtarlar kaybolur, önceki token'lar çözülemez.
    // DataProtection:KeysPath verilirse (container'da kalıcı volume) oraya yazılır.
    public static IServiceCollection AddPersistentDataProtection(this IServiceCollection services, IConfiguration configuration)
    {
        if (configuration["DataProtection:KeysPath"] is { Length: > 0 } path)
            services.AddDataProtection().SetApplicationName("crm-api").PersistKeysToFileSystem(new DirectoryInfo(path));
        return services;
    }

    // CORS (Adım 17): tarayıcı, sayfanın geldiği adresten (origin) BAŞKA bir adrese yapılan isteği varsayılan olarak engeller.
    // Arayüz ayrı bir adreste yayınlanırsa (ör. https://app.ornek.com → https://api.ornek.com) API bu origin'e izin vermeli.
    // Geliştirmede gerek yok: Vite dev sunucusu /api ve /hubs isteklerini proxy'ler (aynı origin). Liste boşsa CORS kapalı.
    public const string CorsPolicy = "web";

    public static IServiceCollection AddWebCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
        services.AddCors(o => o.AddPolicy(CorsPolicy, p =>
        {
            if (origins.Length > 0)
                p.WithOrigins(origins)                  // Asla AllowAnyOrigin + kimlik bilgisi: her site API'yi çağırabilir olurdu
                 .AllowAnyHeader()
                 .AllowAnyMethod()
                 .AllowCredentials()                    // SignalR (WebSocket/SSE) için gerekli
                 .WithExposedHeaders("Content-Disposition", "Retry-After");   // JS dosya adını ve bekleme süresini okuyabilsin
        }));
        return services;
    }

    public static WebApplication UseReverseProxySupport(this WebApplication app)
    {
        if (app.Configuration.GetValue("ReverseProxy:Enabled", false))
            app.UseForwardedHeaders();
        return app;
    }

    public static WebApplication MapHealthEndpoints(this WebApplication app)
    {
        // /health/live: hiçbir kontrol çalıştırmaz (Predicate false) → süreç cevap veriyorsa 200
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        // /health/ready: veritabanı + Redis. Degraded (Redis yok) da 200 döner; Unhealthy 503.
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = c => c.Tags.Contains(HealthSetup.ReadyTag),
            ResponseWriter = WriteJson
        }).AllowAnonymous();
        return app;
    }

    // Varsayılan yanıt sadece "Healthy" metni; hangi bağımlılığın sorunlu olduğunu görmek için JSON.
    // Hata mesajı (exception) yazılmıyor: bağlantı dizesi gibi bilgileri anonim istemciye sızdırmasın.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All)   // "ulaşılamıyor" kaçışsız
    };

    private static Task WriteJson(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        return context.Response.WriteAsync(JsonSerializer.Serialize(new
        {
            status = report.Status.ToString(),
            durationMs = (int)report.TotalDuration.TotalMilliseconds,
            checks = report.Entries.ToDictionary(e => e.Key, e => new
            {
                status = e.Value.Status.ToString(),
                durationMs = (int)e.Value.Duration.TotalMilliseconds,
                description = e.Value.Description
            })
        }, JsonOptions));
    }
}
