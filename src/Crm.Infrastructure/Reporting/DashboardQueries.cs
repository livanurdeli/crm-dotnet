using Crm.Application.Common.Security;
using Crm.Application.Common.Time;
using Crm.Application.Dashboard;
using Crm.Domain.Enums;
using Crm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crm.Infrastructure.Reporting;

// Dashboard'un ham SQL sorguları. Database.SqlQuery<T>($"...{x}..."): {x} yerleri SQL PARAMETRESİ olur
// (string birleştirme değil) → SQL injection yok. Kolon adları T'nin property adlarıyla aynı olmalı ("WonThisMonth").
// Silinmiş fırsatlar (is_deleted) ham SQL'de global query filter UYGULANMAZ → her sorguda elle "NOT d.is_deleted".
// Ayrıntılı açıklamalar ve denemeler: sql/04-raporlama-sql.sql
public sealed class DashboardQueries(CrmDbContext db) : IDashboardQueries
{
    private const string TimeZone = BusinessTime.ZoneId;    // "Bu ay" Türkiye saatine göre (Application ile aynı tanım)

    public async Task<SalesSummaryResponse> GetSummaryAsync(AccessScope scope, string currency, CancellationToken ct)
    {
        var (all, owners) = (scope.All, scope.OwnerIds);
        // Tek tarama, birden çok toplam: "SUM(...) FILTER (WHERE ...)" her toplamı kendi koşuluyla hesaplar
        // (CASE WHEN ... THEN amount END ile aynı, daha okunur). Beş ayrı sorgu yerine tablo bir kez okunur.
        var row = await db.Database.SqlQuery<SummaryRow>($"""
            WITH bounds AS (
                SELECT date_trunc('month', now() AT TIME ZONE {TimeZone}) AS this_month,
                       now() AT TIME ZONE {TimeZone} AS local_now
            ),
            scoped AS (
                SELECT d.stage, d.amount, d.closed_at AT TIME ZONE {TimeZone} AS closed_local, d.closed_at
                FROM deals d
                WHERE NOT d.is_deleted AND d.currency = {currency} AND ({all} OR d.owner_id = ANY ({owners}))
            )
            SELECT
                COALESCE(SUM(s.amount) FILTER (WHERE s.stage = 'Won' AND s.closed_local >= b.this_month), 0) AS "WonThisMonth",
                (COUNT(*) FILTER (WHERE s.stage = 'Won' AND s.closed_local >= b.this_month))::int        AS "WonCountThisMonth",
                COALESCE(SUM(s.amount) FILTER (WHERE s.stage = 'Won'
                    AND s.closed_local >= b.this_month - interval '1 month'
                    AND s.closed_local <  b.local_now  - interval '1 month'), 0)                        AS "WonLastMonthToDate",
                COALESCE(SUM(s.amount) FILTER (WHERE s.stage = 'Won'
                    AND s.closed_local >= b.this_month - interval '1 month'
                    AND s.closed_local <  b.this_month), 0)                                             AS "WonLastMonth",
                (COUNT(*) FILTER (WHERE s.stage = 'Won'  AND s.closed_at >= now() - interval '90 days'))::int AS "WonLast90Days",
                (COUNT(*) FILTER (WHERE s.stage = 'Lost' AND s.closed_at >= now() - interval '90 days'))::int AS "LostLast90Days",
                (COUNT(*) FILTER (WHERE s.stage NOT IN ('Won', 'Lost')))::int                            AS "OpenDealCount",
                COALESCE(SUM(s.amount) FILTER (WHERE s.stage NOT IN ('Won', 'Lost')), 0)                AS "OpenPipelineAmount"
            FROM bounds b LEFT JOIN scoped s ON true
            GROUP BY b.this_month, b.local_now
            """).SingleAsync(ct);

        var closed = row.WonLast90Days + row.LostLast90Days;
        return new SalesSummaryResponse(
            currency, row.WonThisMonth, row.WonCountThisMonth, row.WonLastMonthToDate, row.WonLastMonth,
            row.WonLastMonthToDate == 0 ? null : Math.Round((row.WonThisMonth - row.WonLastMonthToDate) / row.WonLastMonthToDate * 100, 1),
            closed == 0 ? null : Math.Round(100m * row.WonLast90Days / closed, 1),
            row.WonLast90Days, row.LostLast90Days, row.OpenDealCount, row.OpenPipelineAmount);
    }

    public async Task<IReadOnlyList<FunnelStageResponse>> GetFunnelAsync(AccessScope scope, string currency, int months, CancellationToken ct)
    {
        var (all, owners) = (scope.All, scope.OwnerIds);
        // 1) cohort: son N ayda açılan fırsatlar
        // 2) deepest: her fırsatın tarihçesinde ulaştığı EN İLERİ aşama (Lost sayılmaz; kaybedilen fırsat Lost'tan önce nereye kadar geldi?)
        // 3) "Bu aşamaya veya ötesine ulaşan" = en ileri aşaması >= bu aşama → sondan başa kümülatif toplam: SUM(...) OVER (ORDER BY ord DESC)
        // 4) Dönüşüm oranı: bir önceki aşamaya göre → LAG()
        var rows = await db.Database.SqlQuery<FunnelRow>($"""
            WITH stage_order(stage, ord) AS (
                VALUES ('New', 1), ('Meeting', 2), ('Proposal', 3), ('Negotiation', 4), ('Won', 5)
            ),
            cohort AS (
                SELECT d.id, d.stage, d.amount
                FROM deals d
                WHERE NOT d.is_deleted AND d.currency = {currency} AND ({all} OR d.owner_id = ANY ({owners}))
                  AND d.created_at >= now() - make_interval(months => {months})
            ),
            deepest AS (
                SELECT h.deal_id, MAX(so.ord) AS max_ord
                FROM deal_stage_history h
                JOIN cohort c ON c.id = h.deal_id
                JOIN stage_order so ON so.stage = h.to_stage
                GROUP BY h.deal_id
            ),
            per_stage AS (
                SELECT so.stage, so.ord,
                       COUNT(dp.deal_id) AS ended_here,
                       (SELECT COUNT(*) FROM cohort c WHERE c.stage = so.stage) AS current_count,
                       (SELECT COALESCE(SUM(c.amount), 0) FROM cohort c WHERE c.stage = so.stage) AS current_amount
                FROM stage_order so
                LEFT JOIN deepest dp ON dp.max_ord = so.ord
                GROUP BY so.stage, so.ord
            ),
            reached AS (
                SELECT stage, ord, current_count, current_amount,
                       SUM(ended_here) OVER (ORDER BY ord DESC) AS reached
                FROM per_stage
            )
            SELECT stage AS "Stage",
                   reached::int AS "Reached",
                   ROUND(100.0 * reached / NULLIF(LAG(reached) OVER (ORDER BY ord), 0), 1) AS "ConversionFromPreviousPercent",
                   current_count::int AS "CurrentCount",
                   current_amount AS "CurrentAmount"
            FROM reached
            ORDER BY ord
            """).ToListAsync(ct);

        return rows.Select(r => new FunnelStageResponse(Enum.Parse<DealStage>(r.Stage), r.Reached, r.ConversionFromPreviousPercent,
                                                         r.CurrentCount, r.CurrentAmount)).ToList();
    }

    public async Task<IReadOnlyList<LeaderboardEntryResponse>> GetLeaderboardAsync(
        AccessScope scope, string currency, DateTime fromUtc, CancellationToken ct)
    {
        var (all, owners) = (scope.All, scope.OwnerIds);
        // GROUP BY owner + HAVING (dönemde en az bir kapanış yapmış olanlar), RANK() ile sıralama (eşit tutara aynı sıra),
        // SUM(...) OVER () ile toplam içindeki pay (her satırda tüm tablonun toplamı; ayrı sorgu gerekmez).
        var rows = await db.Database.SqlQuery<LeaderboardRow>($"""
            SELECT
                RANK() OVER (ORDER BY COALESCE(SUM(d.amount) FILTER (WHERE d.stage = 'Won'), 0) DESC)::int AS "Rank",
                d.owner_id AS "OwnerId",
                COALESCE(SUM(d.amount) FILTER (WHERE d.stage = 'Won'), 0) AS "WonAmount",
                (COUNT(*) FILTER (WHERE d.stage = 'Won'))::int  AS "WonCount",
                (COUNT(*) FILTER (WHERE d.stage = 'Lost'))::int AS "LostCount",
                ROUND(100.0 * COUNT(*) FILTER (WHERE d.stage = 'Won') / COUNT(*), 1) AS "WinRatePercent",
                COALESCE(ROUND(100.0 * COALESCE(SUM(d.amount) FILTER (WHERE d.stage = 'Won'), 0)
                    / NULLIF(SUM(SUM(d.amount) FILTER (WHERE d.stage = 'Won')) OVER (), 0), 1), 0) AS "SharePercent"
            FROM deals d
            WHERE NOT d.is_deleted AND d.currency = {currency} AND ({all} OR d.owner_id = ANY ({owners}))
              AND d.stage IN ('Won', 'Lost') AND d.closed_at >= {fromUtc}
            GROUP BY d.owner_id
            HAVING COUNT(*) > 0
            ORDER BY "Rank", d.owner_id
            """).ToListAsync(ct);

        return rows.Select(r => new LeaderboardEntryResponse(r.Rank, r.OwnerId, "", r.WonAmount, r.WonCount, r.LostCount,
                                                              r.WinRatePercent, r.SharePercent)).ToList();
    }

    public async Task<IReadOnlyList<MonthlyTrendResponse>> GetTrendAsync(AccessScope scope, string currency, CancellationToken ct)
    {
        var (all, owners) = (scope.All, scope.OwnerIds);
        // generate_series: satışın OLMADIĞI aylar da 0 ile görünsün (LEFT JOIN). LAG: önceki ayın değeri.
        // SUM OVER (ORDER BY month): o aya kadarki kümülatif toplam.
        var rows = await db.Database.SqlQuery<TrendRow>($"""
            WITH months AS (
                SELECT generate_series(
                    date_trunc('month', now() AT TIME ZONE {TimeZone}) - interval '11 months',
                    date_trunc('month', now() AT TIME ZONE {TimeZone}),
                    interval '1 month') AS month
            ),
            won AS (
                SELECT date_trunc('month', d.closed_at AT TIME ZONE {TimeZone}) AS month,
                       SUM(d.amount) AS amount, COUNT(*) AS cnt
                FROM deals d
                WHERE NOT d.is_deleted AND d.currency = {currency} AND ({all} OR d.owner_id = ANY ({owners}))
                  AND d.stage = 'Won' AND d.closed_at >= now() - interval '13 months'
                GROUP BY 1
            )
            SELECT m.month::date AS "Month",
                   COALESCE(w.amount, 0) AS "WonAmount",
                   COALESCE(w.cnt, 0)::int AS "WonCount",
                   COALESCE(w.amount, 0) - LAG(COALESCE(w.amount, 0)) OVER (ORDER BY m.month) AS "ChangeFromPrevious",
                   SUM(COALESCE(w.amount, 0)) OVER (ORDER BY m.month) AS "RunningTotal"
            FROM months m
            LEFT JOIN won w ON w.month = m.month
            ORDER BY m.month
            """).ToListAsync(ct);

        return rows.Select(r => new MonthlyTrendResponse(r.Month, r.WonAmount, r.WonCount, r.ChangeFromPrevious, r.RunningTotal)).ToList();
    }

    // SqlQuery<T> sonuç satırları (sadece bu sınıf içinde; dışarıya DTO'lar çıkar)
    private sealed class SummaryRow
    {
        public decimal WonThisMonth { get; init; }
        public int WonCountThisMonth { get; init; }
        public decimal WonLastMonthToDate { get; init; }
        public decimal WonLastMonth { get; init; }
        public int WonLast90Days { get; init; }
        public int LostLast90Days { get; init; }
        public int OpenDealCount { get; init; }
        public decimal OpenPipelineAmount { get; init; }
    }

    private sealed class FunnelRow
    {
        public string Stage { get; init; } = "";
        public int Reached { get; init; }
        public decimal? ConversionFromPreviousPercent { get; init; }
        public int CurrentCount { get; init; }
        public decimal CurrentAmount { get; init; }
    }

    private sealed class LeaderboardRow
    {
        public int Rank { get; init; }
        public int OwnerId { get; init; }
        public decimal WonAmount { get; init; }
        public int WonCount { get; init; }
        public int LostCount { get; init; }
        public decimal? WinRatePercent { get; init; }
        public decimal SharePercent { get; init; }
    }

    private sealed class TrendRow
    {
        public DateOnly Month { get; init; }
        public decimal WonAmount { get; init; }
        public int WonCount { get; init; }
        public decimal? ChangeFromPrevious { get; init; }
        public decimal RunningTotal { get; init; }
    }
}
