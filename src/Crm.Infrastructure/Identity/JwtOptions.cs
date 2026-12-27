namespace Crm.Infrastructure.Identity;

// appsettings.json → "Jwt" bölümü. Key gizlidir: appsettings'e DEĞİL User Secrets'a (yayında ortam değişkenine) konur.
public class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "";               // Token'ı kim üretti (bu API)
    public string Audience { get; set; } = "";             // Token kimin için (bu API'nin istemcileri)
    public string Key { get; set; } = "";                  // HMAC-SHA256 imza anahtarı, en az 32 karakter
    public int AccessTokenMinutes { get; set; } = 15;      // Kısa: çalınırsa zarar süresi sınırlı
    public int RefreshTokenDays { get; set; } = 7;
}
