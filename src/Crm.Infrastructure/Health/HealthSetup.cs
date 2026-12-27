using Crm.Infrastructure.Persistence;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Crm.Infrastructure.Health;

// Sağlık kontrolleri (Adım 16). İki ayrı soru:
//   - "live" (canlı mı?): süreç ayakta ve istek alabiliyor mu? Bağımlılıklara BAKMAZ. Başarısızsa orkestratör
//     (Docker/Kubernetes) container'ı yeniden başlatır. Veritabanı çöktü diye API'yi yeniden başlatmak işe yaramaz.
//   - "ready" (hazır mı?): veritabanı ve Redis'e ulaşılabiliyor mu? Başarısızsa load balancer trafiği bu örneğe
//     göndermez ama süreci öldürmez.
public static class HealthSetup
{
    public const string ReadyTag = "ready";

    public static IServiceCollection AddInfrastructureHealthChecks(this IServiceCollection services, IConfiguration configuration)
    {
        var checks = services.AddHealthChecks()
            // DbContext ile "SELECT 1" benzeri bir bağlantı testi (CanConnectAsync)
            .AddDbContextCheck<CrmDbContext>("postgres", HealthStatus.Unhealthy, [ReadyTag]);

        // Redis sadece yapılandırıldıysa. Çökmesi "Degraded": HybridCache L1 ile çalışmaya devam eder, sadece paylaşım yok.
        if (!string.IsNullOrWhiteSpace(configuration.GetConnectionString("Redis")))
            checks.AddCheck<RedisHealthCheck>("redis", HealthStatus.Degraded, [ReadyTag]);
        return services;
    }
}

internal sealed class RedisHealthCheck(IDistributedCache cache) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            // Anahtar yok; bağlantı + gidiş-dönüş yeterli. WaitAsync: Redis istemcisi bağlanamazken iptal belirtecini
            // dinlemiyor (kendi 5 sn'lik zaman aşımını bekliyor); sağlık kontrolü 2 sn'den uzun sürmesin.
            await cache.GetAsync("health:ping", ct).WaitAsync(TimeSpan.FromSeconds(2), ct);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex)
        {
            return new HealthCheckResult(context.Registration.FailureStatus, "Redis'e ulaşılamıyor", ex);
        }
    }
}
