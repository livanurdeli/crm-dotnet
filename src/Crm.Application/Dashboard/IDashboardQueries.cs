using Crm.Application.Common.Security;

namespace Crm.Application.Dashboard;

// Rapor sorguları. Gerçeği Infrastructure'da: GROUP BY, FILTER, window function'lar (RANK, LAG, SUM OVER) ve
// generate_series içeren ham PostgreSQL SQL'i. Neden LINQ değil? Bu sorgular LINQ ile ya hiç yazılamıyor
// (window function) ya da okunmaz hâle geliyor; raporlama, ham SQL'in doğru araç olduğu yer.
// Application sadece "ne istediğini" bilir; SQL lehçesi Infrastructure'da kalır.
public interface IDashboardQueries
{
    Task<SalesSummaryResponse> GetSummaryAsync(AccessScope scope, string currency, CancellationToken ct);
    Task<IReadOnlyList<FunnelStageResponse>> GetFunnelAsync(AccessScope scope, string currency, int months, CancellationToken ct);
    Task<IReadOnlyList<LeaderboardEntryResponse>> GetLeaderboardAsync(AccessScope scope, string currency, DateTime fromUtc, CancellationToken ct);
    Task<IReadOnlyList<MonthlyTrendResponse>> GetTrendAsync(AccessScope scope, string currency, CancellationToken ct);
}
