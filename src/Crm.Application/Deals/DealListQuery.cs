using Crm.Application.Common.Paging;
using Crm.Application.Common.Validation;
using Crm.Domain.Enums;
using FluentValidation;

namespace Crm.Application.Deals;

// GET /api/deals?stage=Proposal&stage=Negotiation&minAmount=50000&maxAmount=250000&currency=TRY
//               &closeFrom=2027-01-01&closeTo=2027-03-31&ownerId=3&search=lisans&sort=-amount&page=1&pageSize=20
// Birden çok aşama: aynı parametreyi tekrarla (?stage=A&stage=B) → SQL'de "stage IN (...)".
public sealed class DealListQuery : PageQuery
{
    public static readonly string[] SortFields = ["createdAt", "amount", "expectedCloseDate", "title"];

    public DealStage[]? Stage { get; init; }
    public bool? IsOpen { get; init; }              // true: Won/Lost hariç, false: sadece kapananlar
    public bool? IsOverdue { get; init; }           // Kapanış tarihi geçmiş açık fırsatlar (Adım 12)
    public decimal? MinAmount { get; init; }
    public decimal? MaxAmount { get; init; }
    public string? Currency { get; init; }
    public DateOnly? CloseFrom { get; init; }        // Beklenen kapanış tarihi aralığı (dahil)
    public DateOnly? CloseTo { get; init; }
    public int? OwnerId { get; init; }
    public int? CompanyId { get; init; }
    public string? Search { get; init; }            // Başlıkta geçen metin
}

public class DealListQueryValidator : AbstractValidator<DealListQuery>
{
    public DealListQueryValidator()
    {
        this.AddPagingRules(DealListQuery.SortFields);
        RuleForEach(x => x.Stage).IsInEnum();
        RuleFor(x => x.MinAmount).GreaterThanOrEqualTo(0).When(x => x.MinAmount is not null);
        RuleFor(x => x.MaxAmount).GreaterThanOrEqualTo(x => x.MinAmount!.Value)
            .When(x => x.MinAmount is not null && x.MaxAmount is not null)
            .WithMessage("En yüksek tutar en düşük tutardan küçük olamaz.");
        RuleFor(x => x.Currency).ValidCurrency();
        RuleFor(x => x.CloseTo).GreaterThanOrEqualTo(x => x.CloseFrom)
            .When(x => x.CloseFrom is not null && x.CloseTo is not null)
            .WithMessage("Bitiş tarihi başlangıçtan önce olamaz.");
        RuleFor(x => x.OwnerId).GreaterThan(0).When(x => x.OwnerId is not null);
        RuleFor(x => x.CompanyId).GreaterThan(0).When(x => x.CompanyId is not null);
        RuleFor(x => x.Search).MaximumLength(100);
    }
}
