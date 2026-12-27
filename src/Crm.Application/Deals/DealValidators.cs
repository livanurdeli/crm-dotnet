using FluentValidation;

namespace Crm.Application.Deals;

// Create ve Update'in ortak kuralları için yardımcı (aynı kuralı iki yerde yazmamak için).
internal static class DealRules
{
    public static readonly string[] Currencies = ["TRY", "USD", "EUR"];

    public static IRuleBuilderOptions<T, decimal> ValidAmount<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.GreaterThan(0)                                 // Tutar > 0
            .PrecisionScale(18, 2, ignoreTrailingZeros: true)   // En fazla 2 kuruş hanesi: 10.555 reddedilir (DB sessizce yuvarlamasın)
            .WithMessage("Tutar en fazla 16 tam ve 2 kuruş hanesi içerebilir (ör. 125000.50).");

    public static IRuleBuilderOptions<T, string?> ValidCurrency<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(c => c is null || Currencies.Contains(c))
            .WithMessage($"Para birimi şunlardan biri olmalı: {string.Join(", ", Currencies)}.");
}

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
