using Crm.Application.Common.Paging;
using Crm.Domain.Enums;
using FluentValidation;

namespace Crm.Application.Activities;

// GET /api/activities?type=Meeting&isCompleted=false&dueFrom=2027-01-01T00:00:00Z&dueTo=...&sort=dueAt
public sealed class ActivityListQuery : PageQuery
{
    public static readonly string[] SortFields = ["dueAt", "createdAt"];

    public ActivityType? Type { get; init; }
    public bool? IsCompleted { get; init; }
    public DateTime? DueFrom { get; init; }
    public DateTime? DueTo { get; init; }
    public int? CompanyId { get; init; }
    public int? DealId { get; init; }
}

public class ActivityListQueryValidator : AbstractValidator<ActivityListQuery>
{
    public ActivityListQueryValidator()
    {
        this.AddPagingRules(ActivityListQuery.SortFields);
        RuleFor(x => x.Type).IsInEnum().When(x => x.Type is not null);
        RuleFor(x => x.DueTo).GreaterThanOrEqualTo(x => x.DueFrom)
            .When(x => x.DueFrom is not null && x.DueTo is not null)
            .WithMessage("Bitiş zamanı başlangıçtan önce olamaz.");
    }
}
