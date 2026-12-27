using FluentValidation;

namespace Crm.Application.Companies;

// FluentValidation: kurallar DTO'nun içinde attribute olarak değil, ayrı bir sınıfta, okunur bir dille yazılır.
// Uzunluk sınırları CompanyConfiguration'daki kolon uzunluklarıyla aynı → uzun değer veritabanına ulaşıp 500 vermez.
public class CreateCompanyRequestValidator : AbstractValidator<CreateCompanyRequest>
{
    public CreateCompanyRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);       // NotEmpty: null, "" ve "   " reddedilir
        RuleFor(x => x.Industry).MaximumLength(100);
        RuleFor(x => x.TaxNumber)
            .Matches(@"^\d{10}$").WithMessage("Vergi numarası tam 10 rakamdan oluşmalı.")
            .When(x => !string.IsNullOrWhiteSpace(x.TaxNumber));  // Boşsa kontrol etme (opsiyonel alan)
        RuleFor(x => x.Phone).MaximumLength(30);
        RuleFor(x => x.Address).MaximumLength(500);
    }
}

public class UpdateCompanyRequestValidator : AbstractValidator<UpdateCompanyRequest>
{
    public UpdateCompanyRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Industry).MaximumLength(100);
        RuleFor(x => x.TaxNumber)
            .Matches(@"^\d{10}$").WithMessage("Vergi numarası tam 10 rakamdan oluşmalı.")
            .When(x => !string.IsNullOrWhiteSpace(x.TaxNumber));
        RuleFor(x => x.Phone).MaximumLength(30);
        RuleFor(x => x.Address).MaximumLength(500);
    }
}
