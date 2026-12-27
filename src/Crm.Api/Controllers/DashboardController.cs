using Crm.Application.Dashboard;
using Microsoft.AspNetCore.Mvc;

namespace Crm.Api.Controllers;

// Satış raporları. Herkes kendi kapsamını görür (temsilci kendi, müdür ekibi, admin herkes).
// İlk çağrı veritabanından hesaplanır, sonrakiler cache'ten gelir; fırsat değişince cache temizlenir.
[ApiController]
[Route("api/dashboard")]
public class DashboardController(IDashboardService dashboard) : ControllerBase
{
    // GET /api/dashboard/summary?currency=TRY — bu ay vs geçen ay, kazanma oranı, açık huni
    [HttpGet("summary")]
    public async Task<SalesSummaryResponse> GetSummary([FromQuery] DashboardQuery query, CancellationToken ct)
        => await dashboard.GetSummaryAsync(query, ct);

    // GET /api/dashboard/funnel?currency=TRY&months=12
    [HttpGet("funnel")]
    public async Task<IReadOnlyList<FunnelStageResponse>> GetFunnel([FromQuery] FunnelQuery query, CancellationToken ct)
        => await dashboard.GetFunnelAsync(query, ct);

    // GET /api/dashboard/leaderboard?currency=TRY&period=month|quarter|year
    [HttpGet("leaderboard")]
    public async Task<IReadOnlyList<LeaderboardEntryResponse>> GetLeaderboard([FromQuery] LeaderboardQuery query, CancellationToken ct)
        => await dashboard.GetLeaderboardAsync(query, ct);

    // GET /api/dashboard/trend?currency=TRY — son 12 ay
    [HttpGet("trend")]
    public async Task<IReadOnlyList<MonthlyTrendResponse>> GetTrend([FromQuery] DashboardQuery query, CancellationToken ct)
        => await dashboard.GetTrendAsync(query, ct);
}
