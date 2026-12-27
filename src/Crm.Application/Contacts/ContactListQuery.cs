using Crm.Application.Common.Paging;
using FluentValidation;

namespace Crm.Application.Contacts;

// GET /api/contacts?search=ayşe&companyId=5&sort=lastName&page=1
public sealed class ContactListQuery : PageQuery
{
    public static readonly string[] SortFields = ["lastName", "createdAt"];

    public string? Search { get; init; }        // Ad, soyad veya e-postada geçen metin
    public int? CompanyId { get; init; }
}

public class ContactListQueryValidator : AbstractValidator<ContactListQuery>
{
    public ContactListQueryValidator()
    {
        this.AddPagingRules(ContactListQuery.SortFields);
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.CompanyId).GreaterThan(0).When(x => x.CompanyId is not null);
    }
}
