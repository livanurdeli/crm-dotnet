using FluentValidation;

namespace Crm.Application.Products;

// Create ve Update aynı fiyat/KDV kurallarını kullanır (tek yerde)
internal static class ProductRules
{
    public static IRuleBuilderOptions<T, decimal> ValidUnitPrice<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.GreaterThanOrEqualTo(0)
            .PrecisionScale(18, 2, ignoreTrailingZeros: true).WithMessage("Fiyat en fazla 2 kuruş hanesi içerebilir.");

    public static IRuleBuilderOptions<T, decimal> ValidVatRate<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.InclusiveBetween(0, 100)
            .PrecisionScale(5, 2, ignoreTrailingZeros: true).WithMessage("KDV oranı en fazla 2 ondalık hane içerebilir.");
}

public class CreateProductRequestValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.UnitPrice).ValidUnitPrice();
        RuleFor(x => x.VatRate).ValidVatRate();
    }
}

public class UpdateProductRequestValidator : AbstractValidator<UpdateProductRequest>
{
    public UpdateProductRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.UnitPrice).ValidUnitPrice();
        RuleFor(x => x.VatRate).ValidVatRate();
    }
}
