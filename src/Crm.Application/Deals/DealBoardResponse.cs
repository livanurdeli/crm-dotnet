using Crm.Domain.Enums;
using FluentValidation;

namespace Crm.Application.Deals;

// GET /api/deals/board — Kanban: her aşama bir sütun. Sütunda toplam adet, para birimine göre toplam tutar
// ve en fazla CardLimit kart. Kapanan sütunlar (Won/Lost) sadece son ClosedWithinDays günü gösterir.
public record DealBoardResponse(IReadOnlyList<DealBoardColumn> Columns);

public record DealBoardColumn(DealStage Stage, int Count, IReadOnlyList<CurrencyTotal> Totals, IReadOnlyList<DealCard> Deals);

public record CurrencyTotal(string Currency, decimal Amount);

public record DealCard(int Id, string Title, decimal Amount, string Currency, string CompanyName,
                       int OwnerId, DateOnly? ExpectedCloseDate, uint Version);

public sealed class DealBoardQuery
{
    public int? OwnerId { get; init; }
    public int CardLimit { get; init; } = 20;
    public int ClosedWithinDays { get; init; } = 30;
}

public class DealBoardQueryValidator : AbstractValidator<DealBoardQuery>
{
    public DealBoardQueryValidator()
    {
        RuleFor(x => x.CardLimit).InclusiveBetween(1, 100);
        RuleFor(x => x.ClosedWithinDays).InclusiveBetween(1, 365);
        RuleFor(x => x.OwnerId).GreaterThan(0).When(x => x.OwnerId is not null);
    }
}
