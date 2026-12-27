using System.IO.Compression;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.ResponseCompression;

namespace Crm.Api.Common.Performance;

public static class PerformanceExtensions
{
    public const string ProductsCachePolicy = "products";
    public const string ProductsCacheTag = "products";
    public const string AuthRateLimit = "auth";

    public static IServiceCollection AddApiPerformance(this IServiceCollection services, IConfiguration configuration)
    {
        // ---------- Output caching ----------
        services.AddOutputCache(o =>
            o.AddPolicy(ProductsCachePolicy, b => b
                .AddPolicy<SharedDataOutputCachePolicy>()
                .Expire(TimeSpan.FromMinutes(5))
                .Tag(ProductsCacheTag)));                   // Ürün değişince bu etiketle temizlenir (ProductsController)

        // ---------- Response compression ----------
        // JSON çok tekrar eden metin: 100 firmalık sayfa ~25 KB → gzip ~4 KB, brotli ~3 KB. Ağ yavaşsa fark büyük.
        // EnableForHttps: HTTPS'te sıkıştırma BREACH saldırısına kapı açabilir (gizli bir değer + saldırganın kontrol ettiği
        // metin aynı yanıtta ise). Yanıtlarımızda kullanıcıdan yansıyan metinle birlikte CSRF token gibi bir sır yok; açık.
        services.AddResponseCompression(o =>
        {
            o.EnableForHttps = true;
            o.Providers.Add<BrotliCompressionProvider>();
            o.Providers.Add<GzipCompressionProvider>();
        });
        services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
        services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

        // ---------- Rate limiting ----------
        var enabled = configuration.GetValue("RateLimiting:Enabled", true);
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Giriş/kayıt/yenileme: IP başına dakikada 10 istek (kaba kuvvet şifre denemesine karşı; Identity'nin
            // hesap kilidi tek hesabı korur, bu da çok hesabı deneyen saldırganı yavaşlatır)
            o.AddPolicy(AuthRateLimit, http => !enabled
                ? RateLimitPartition.GetNoLimiter("off")
                : RateLimitPartition.GetFixedWindowLimiter(
                    http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

            // Diğer her şey: kullanıcı başına (giriş yapmadıysa IP) token bucket. Kova 200 jetonla başlar, saniyede 20 dolar:
            // kısa patlamalara (sayfa açılışında 10 paralel istek) izin verir, sürekli yüklenmeyi sınırlar.
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
            {
                if (!enabled)
                    return RateLimitPartition.GetNoLimiter("off");
                var key = http.User.FindFirstValue("sub") is { } sub ? $"user:{sub}" : $"ip:{http.Connection.RemoteIpAddress}";
                return RateLimitPartition.GetTokenBucketLimiter(key, _ => new TokenBucketRateLimiterOptions
                {
                    TokenLimit = 200,
                    TokensPerPeriod = 20,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });

            // 429 da diğer hatalar gibi ProblemDetails + Retry-After başlığı
            o.OnRejected = async (context, ct) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
                var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problems.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Çok fazla istek",
                        Detail = "Kısa sürede çok fazla istek gönderdiniz. Biraz bekleyip tekrar deneyin."
                    }
                });
            };
        });

        return services;
    }
}
