namespace Crm.Application.Common;

// Desteklenen para birimleri ve varsayılan TEK yerde (fırsat, lead dönüşümü, dashboard aynı listeyi kullanır).
// Önceden üç ayrı yerde ["TRY", "USD", "EUR"] kopyası ve dağınık "TRY" sabitleri vardı.
public static class Currencies
{
    public const string Default = "TRY";

    public static readonly string[] Supported = [Default, "USD", "EUR"];

    public static bool IsSupported(string? currency) => currency is not null && Supported.Contains(currency);
}
