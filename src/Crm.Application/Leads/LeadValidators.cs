using Crm.Application.Common.Paging;
using Crm.Application.Common.Validation;
using FluentValidation;

namespace Crm.Application.Leads;

public class CreateLeadRequestValidator : AbstractValidator<CreateLeadRequest>
{
    public CreateLeadRequestValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(30);
        RuleFor(x => x.CompanyName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Title).MaximumLength(100);
        RuleFor(x => x.Source).MaximumLength(100);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public class UpdateLeadRequestValidator : AbstractValidator<UpdateLeadRequest>
{
    public UpdateLeadRequestValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(30);
        RuleFor(x => x.CompanyName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Title).MaximumLength(100);
        RuleFor(x => x.Source).MaximumLength(100);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Status).NotNull().IsInEnum();
    }
}

public class ConvertLeadRequestValidator : AbstractValidator<ConvertLeadRequest>
{
    public ConvertLeadRequestValidator()
    {
        RuleFor(x => x.ExistingCompanyId).GreaterThan(0).When(x => x.ExistingCompanyId is not null);
        RuleFor(x => x.Industry).MaximumLength(100);
        RuleFor(x => x.TaxNumber).ValidTaxNumber();
        // Fırsat kuralları POST /api/deals ile aynı (ortak kurallar: CommonRules)
        RuleFor(x => x.Deal!.Title).NotEmpty().MaximumLength(200).When(x => x.Deal is not null);
        RuleFor(x => x.Deal!.Amount).ValidAmount().When(x => x.Deal is not null);
        RuleFor(x => x.Deal!.Currency).ValidCurrency().When(x => x.Deal is not null);
    }
}

public class LeadListQueryValidator : AbstractValidator<LeadListQuery>
{
    public LeadListQueryValidator()
    {
        this.AddPagingRules(LeadListQuery.SortFields);
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status is not null);
        RuleFor(x => x.Search).MaximumLength(100);
    }
}
