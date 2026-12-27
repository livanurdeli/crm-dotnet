using System.Text.RegularExpressions;
using FluentValidation;

namespace Crm.Application.Common.Validation;

// Birden çok validator'ın paylaştığı kurallar. Aynı kural iki yerde yazılınca biri değişip diğeri unutuluyordu
// (ör. lead dönüşümündeki para birimi listesi elle kopyalanmıştı).
public static partial class CommonRules
{
    // Vergi numarası: boşsa kontrol yok (opsiyonel), doluysa tam 10 rakam
    public static IRuleBuilderOptions<T, string?> ValidTaxNumber<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => string.IsNullOrWhiteSpace(v) || TaxNumberPattern().IsMatch(v))
            .WithMessage("Vergi numarası tam 10 rakamdan oluşmalı.");

    // Para birimi: null serbest (servis varsayılanı kullanır), doluysa desteklenenlerden biri
    public static IRuleBuilderOptions<T, string?> ValidCurrency<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(c => c is null || Currencies.IsSupported(c))
            .WithMessage(CurrencyMessage);

    // Zorunlu para birimi (dashboard sorguları)
    public static IRuleBuilderOptions<T, string> RequiredCurrency<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(Currencies.IsSupported).WithMessage(CurrencyMessage);

    // Tutar > 0 ve en fazla 2 kuruş hanesi: 10.555 reddedilir (DB sessizce yuvarlamasın)
    public static IRuleBuilderOptions<T, decimal> ValidAmount<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.GreaterThan(0)
            .PrecisionScale(18, 2, ignoreTrailingZeros: true)
            .WithMessage("Tutar en fazla 16 tam ve 2 kuruş hanesi içerebilir (ör. 125000.50).");

    private static readonly string CurrencyMessage = $"Para birimi şunlardan biri olmalı: {string.Join(", ", Currencies.Supported)}.";

    [GeneratedRegex(@"^\d{10}$")]
    private static partial Regex TaxNumberPattern();
}
