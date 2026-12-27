namespace Crm.Domain.Common;

// Para yuvarlama kuralı TEK yerde.
// .NET'in Math.Round varsayılanı "banker's rounding"dir (MidpointRounding.ToEven): 2,345 → 2,34, 2,355 → 2,36.
// İstatistikte yanlılığı azaltır ama faturada/teklifte beklenen "ticari yuvarlama" değildir: 2,345 → 2,35.
// Bu yüzden her zaman AwayFromZero ve 2 hane. Para için ASLA double: 0.1 + 0.2 = 0.30000000000000004.
public static class Money
{
    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
