namespace Crm.Infrastructure.Identity;

// Veritabanında saklanan refresh token. Token'ın KENDİSİ değil SHA-256 hash'i saklanır:
// veritabanı sızarsa saldırgan bu hash'lerle oturum açamaz (şifrelerde olduğu gibi).
public class RefreshToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;

    public string TokenHash { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }

    public DateTime? RevokedAt { get; set; }            // Logout veya yenileme sonrası doldurulur
    public string? ReplacedByTokenHash { get; set; }    // Yenilemede yerine geçen token (zinciri izlemek için)

    public bool IsActive(DateTime now) => RevokedAt is null && ExpiresAt > now;
}
