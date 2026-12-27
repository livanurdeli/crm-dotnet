namespace Crm.Application.Common.Time;

// İşin yürüdüğü saat dilimi (Türkiye) TEK yerde. Veritabanı UTC saklar; "bugün", "bu ay", "saat 09:00" gibi kavramlar
// ise kullanıcının yerel saatine göredir: 1 Ocak 00:30 (TSİ) UTC'de hâlâ 31 Aralık'tır.
// Önceden her sınıf kendi "Europe/Istanbul" kopyasını tutuyordu; biri UTC tarih kullanınca (fırsat gecikme işareti)
// gece 00:00–03:00 arasında job ile servis farklı "bugün" görüyordu.
public static class BusinessTime
{
    public const string ZoneId = "Europe/Istanbul";

    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById(ZoneId);

    // Şu anın yerel (TSİ) karşılığı
    public static DateTimeOffset Now(TimeProvider clock) => TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Zone);

    // Yerel takvime göre bugünün tarihi
    public static DateOnly Today(TimeProvider clock) => DateOnly.FromDateTime(Now(clock).DateTime);

    // UTC → yerel saat (e-posta, Excel gibi saat dilimi taşımayan çıktılar için)
    public static DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, Zone);

    // Yerel saat (Kind=Unspecified) → UTC (veritabanı sorgusu sınırları için)
    public static DateTime ToUtc(DateTime local) => TimeZoneInfo.ConvertTimeToUtc(local, Zone);
}
