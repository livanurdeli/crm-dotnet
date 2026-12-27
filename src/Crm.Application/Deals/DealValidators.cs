using Crm.Application.Common.Validation;
using FluentValidation;

namespace Crm.Application.Deals;

public class CreateDealRequestValidator : AbstractValidator<CreateDealRequest>
{
    public CreateDealRequestValidator()
    {
        RuleFor(x => x.CompanyId).GreaterThan(0);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Amount).ValidAmount();
        RuleFor(x => x.Currency).ValidCurrency();
    }
}

public class UpdateDealRequestValidator : AbstractValidator<UpdateDealRequest>
{
    public UpdateDealRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Amount).ValidAmount();
        RuleFor(x => x.Currency).ValidCurrency();
        RuleFor(x => x.Version).NotNull().WithMessage("Version zorunlu: kaydı okuduğunuzdaki 'version' değerini gönderin.");
    }
}

public class ChangeDealStageRequestValidator : AbstractValidator<ChangeDealStageRequest>
{
    public ChangeDealStageRequestValidator()
    {
        RuleFor(x => x.Stage).NotNull().IsInEnum();         // IsInEnum: JSON'da 99 gibi tanımsız sayı gelirse reddet
        RuleFor(x => x.LostReason).MaximumLength(500);      // "Lost için zorunlu" kuralı domain'de (Deal.ChangeStage)
        RuleFor(x => x.Version).NotNull().WithMessage("Version zorunlu: kaydı okuduğunuzdaki 'version' değerini gönderin.");
    }
}
