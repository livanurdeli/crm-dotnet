using Crm.Application.Common.Security;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;

namespace Crm.Application.Dashboard;

public interface IDashboardService
{
    Task<SalesSummaryResponse> GetSummaryAsync(DashboardQuery query, CancellationToken ct);
    Task<IReadOnlyList<FunnelStageResponse>> GetFunnelAsync(FunnelQuery query, CancellationToken ct);
    Task<IReadOnlyList<LeaderboardEntryResponse>> GetLeaderboardAsync(LeaderboardQuery query, CancellationToken ct);
    Task<IReadOnlyList<MonthlyTrendResponse>> GetTrendAsync(DashboardQuery query, CancellationToken ct);
}

// CACHE-ASIDE: önce cache'e bak; yoksa veritabanından hesapla, cache'e koy, dön. HybridCache bunu tek çağrıda yapar
// (GetOrCreateAsync) ve iki katmanlıdır: L1 = bu sunucunun belleği (çok hızlı), L2 = Redis (sunucular arası paylaşılır,
// uygulama yeniden başlasa da durur). Aynı anahtar için aynı anda gelen 100 istekte veritabanına SADECE BİR sorgu gider
// (stampede protection); diğerleri onun sonucunu bekler.
//
// Anahtar kapsamı içerir: temsilci kendi rakamlarını, müdür ekibininkini, admin herkesinkini görür → farklı anahtarlar.
// Hepsi "dashboard" etiketli: fırsat değişince TEK çağrıyla hepsi geçersiz kılınır (bkz. Infrastructure
// DashboardCacheInvalidationInterceptor). TTL güvenlik ağıdır: invalidation bir yerde kaçarsa veri en fazla 10 dk eski kalır.
public sealed class DashboardService(
    IDashboardQueries queries,
    IAccessScopeProvider scopes,
    IUserDirectory users,
    HybridCache cache,
    TimeProvider clock,
    ILogger<DashboardService> logger) : IDashboardService
{
    public const string CacheTag = "dashboard";

    private static readonly HybridCacheEntryOptions CacheOptions = new()
    {
        Expiration = TimeSpan.FromMinutes(10),              // L2 (Redis) ve genel ömür
        LocalCacheExpiration = TimeSpan.FromMinutes(2)      // L1 (bellek) daha kısa: diğer sunuculardaki değişiklikler çabuk yansısın
    };

    private static readonly string[] Tags = [CacheTag];

    public async Task<SalesSummaryResponse> GetSummaryAsync(DashboardQuery query, CancellationToken ct)
    {
        var scope = await scopes.GetAsync(ct);
        return await cache.GetOrCreateAsync(
            $"dashboard:summary:{query.Currency}:{ScopeKey(scope)}",
            (scope, query.Currency),
            async (state, token) => { Miss("summary"); return await queries.GetSummaryAsync(state.scope, state.Currency, token); },
            CacheOptions, Tags, ct);
    }

    public async Task<IReadOnlyList<FunnelStageResponse>> GetFunnelAsync(FunnelQuery query, CancellationToken ct)
    {
        var scope = await scopes.GetAsync(ct);
        return await cache.GetOrCreateAsync(
            $"dashboard:funnel:{query.Currency}:{query.Months}:{ScopeKey(scope)}",
            (scope, query.Currency, query.Months),
            async (state, token) => { Miss("funnel"); return await queries.GetFunnelAsync(state.scope, state.Currency, state.Months, token); },
            CacheOptions, Tags, ct);
    }

    public async Task<IReadOnlyList<LeaderboardEntryResponse>> GetLeaderboardAsync(LeaderboardQuery query, CancellationToken ct)
    {
        var scope = await scopes.GetAsync(ct);
        var from = PeriodStart(query.Period);
        return await cache.GetOrCreateAsync(
            $"dashboard:leaderboard:{query.Currency}:{query.Period}:{ScopeKey(scope)}",
            (scope, query.Currency, from),
            async (state, token) =>
            {
                Miss("leaderboard");
                var rows = await queries.GetLeaderboardAsync(state.scope, state.Currency, state.from, token);
                var names = await users.GetDisplayNamesAsync(rows.Select(r => r.OwnerId).ToArray(), token);
                return (IReadOnlyList<LeaderboardEntryResponse>)rows
                    .Select(r => r with { OwnerName = names.GetValueOrDefault(r.OwnerId, $"Kullanıcı #{r.OwnerId}") })
                    .ToList();
            },
            CacheOptions, Tags, ct);
    }

    public async Task<IReadOnlyList<MonthlyTrendResponse>> GetTrendAsync(DashboardQuery query, CancellationToken ct)
    {
        var scope = await scopes.GetAsync(ct);
        return await cache.GetOrCreateAsync(
            $"dashboard:trend:{query.Currency}:{ScopeKey(scope)}",
            (scope, query.Currency),
            async (state, token) => { Miss("trend"); return await queries.GetTrendAsync(state.scope, state.Currency, token); },
            CacheOptions, Tags, ct);
    }

    // "all" veya "o:3-5-6": aynı kapsamı gören herkes aynı cache girdisini paylaşır (iki temsilci değil, ama aynı müdürün tüm istekleri)
    private static string ScopeKey(AccessScope scope) =>
        scope.All ? "all" : "o:" + string.Join('-', scope.OwnerIds.Order());

    private DateTime PeriodStart(string period)
    {
        var tr = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Istanbul);
        var local = period switch
        {
            "year" => new DateTime(tr.Year, 1, 1),
            "quarter" => new DateTime(tr.Year, (tr.Month - 1) / 3 * 3 + 1, 1),
            _ => new DateTime(tr.Year, tr.Month, 1)
        };
        return TimeZoneInfo.ConvertTimeToUtc(local, Istanbul);
    }

    // "Bu ay" Türkiye saatine göre: 1 Ocak 00:30 (TSİ) UTC'de hâlâ 31 Aralık'tır
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    private void Miss(string kind) => logger.LogInformation("Dashboard cache MISS: {Kind} veritabanından hesaplanıyor", kind);
}
