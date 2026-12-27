using Crm.Domain.Enums;
using FluentValidation;

namespace Crm.Application.Dashboard;

// Tüm tutarlar TEK para biriminde (?currency=TRY): TRY ile USD'yi toplamak anlamsız. Kur çevrimi bu projenin kapsamında değil.

// GET /api/dashboard/summary
public record SalesSummaryResponse(
    string Currency,
    decimal WonThisMonth,               // Bu ayın başından şu ana kadar kazanılan
    int WonCountThisMonth,
    decimal WonLastMonthToDate,         // Geçen ayın AYNI dönemi (1'i ile bugünün gün numarası arası): adil karşılaştırma
    decimal WonLastMonth,               // Geçen ayın tamamı
    decimal? ChangePercent,             // Bu ay vs geçen ayın aynı dönemi; geçen ay 0 ise null (sıfıra bölme)
    decimal? WinRatePercent,            // Son 90 günde kapananlar içinde kazanılanların oranı
    int WonLast90Days,
    int LostLast90Days,
    int OpenDealCount,
    decimal OpenPipelineAmount);

// GET /api/dashboard/funnel — son N ayda açılan fırsatlar her aşamaya ne kadar ulaştı?
public record FunnelStageResponse(
    DealStage Stage,
    int Reached,                        // Bu aşamaya VEYA daha ilerisine ulaşan fırsat sayısı
    decimal? ConversionFromPreviousPercent,
    int CurrentCount,                   // Şu an bu aşamada duran
    decimal CurrentAmount);

// GET /api/dashboard/leaderboard
public record LeaderboardEntryResponse(
    int Rank,
    int OwnerId,
    string OwnerName,
    decimal WonAmount,
    int WonCount,
    int LostCount,
    decimal? WinRatePercent,
    decimal SharePercent);              // Ekibin toplam kazancındaki payı

// GET /api/dashboard/trend — son 12 ay
public record MonthlyTrendResponse(
    DateOnly Month,
    decimal WonAmount,
    int WonCount,
    decimal? ChangeFromPrevious,        // Bir önceki aya göre fark (LAG window function)
    decimal RunningTotal);              // Kümülatif toplam (SUM OVER)

public sealed class DashboardQuery
{
    public string Currency { get; init; } = "TRY";
}

public sealed class FunnelQuery
{
    public string Currency { get; init; } = "TRY";
    public int Months { get; init; } = 12;
}

public sealed class LeaderboardQuery
{
    public string Currency { get; init; } = "TRY";
    public string Period { get; init; } = "month";      // month | quarter | year
}

internal static class DashboardRules
{
    public static readonly string[] Currencies = ["TRY", "USD", "EUR"];
    public static readonly string[] Periods = ["month", "quarter", "year"];
}

public class DashboardQueryValidator : AbstractValidator<DashboardQuery>
{
    public DashboardQueryValidator() =>
        RuleFor(x => x.Currency).Must(c => DashboardRules.Currencies.Contains(c)).WithMessage("Para birimi TRY, USD veya EUR olmalı.");
}

public class FunnelQueryValidator : AbstractValidator<FunnelQuery>
{
    public FunnelQueryValidator()
    {
        RuleFor(x => x.Currency).Must(c => DashboardRules.Currencies.Contains(c)).WithMessage("Para birimi TRY, USD veya EUR olmalı.");
        RuleFor(x => x.Months).InclusiveBetween(1, 36);
    }
}

public class LeaderboardQueryValidator : AbstractValidator<LeaderboardQuery>
{
    public LeaderboardQueryValidator()
    {
        RuleFor(x => x.Currency).Must(c => DashboardRules.Currencies.Contains(c)).WithMessage("Para birimi TRY, USD veya EUR olmalı.");
        RuleFor(x => x.Period).Must(p => DashboardRules.Periods.Contains(p)).WithMessage("Dönem month, quarter veya year olmalı.");
    }
}
