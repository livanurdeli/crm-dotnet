using FluentValidation;

namespace Crm.Application.Products;

public class CreateProductRequestValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0)
            .PrecisionScale(18, 2, ignoreTrailingZeros: true).WithMessage("Fiyat en fazla 2 kuruş hanesi içerebilir.");
        RuleFor(x => x.VatRate).InclusiveBetween(0, 100)
            .PrecisionScale(5, 2, ignoreTrailingZeros: true).WithMessage("KDV oranı en fazla 2 ondalık hane içerebilir.");
    }
}

public class UpdateProductRequestValidator : AbstractValidator<UpdateProductRequest>
{
    public UpdateProductRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0)
            .PrecisionScale(18, 2, ignoreTrailingZeros: true).WithMessage("Fiyat en fazla 2 kuruş hanesi içerebilir.");
        RuleFor(x => x.VatRate).InclusiveBetween(0, 100)
            .PrecisionScale(5, 2, ignoreTrailingZeros: true).WithMessage("KDV oranı en fazla 2 ondalık hane içerebilir.");
    }
}
