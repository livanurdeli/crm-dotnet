using Microsoft.AspNetCore.Identity;

namespace Crm.Infrastructure.Identity;

// Sistemin kullanıcısı. IdentityUser<int>: Identity'nin hazır alanları (Email, PasswordHash, LockoutEnd,
// AccessFailedCount...) + int tipinde Id (varsayılan string/Guid yerine; diğer tablolarımızla uyumlu).
// Infrastructure'da duruyor çünkü Identity'ye bağımlı; Domain sadece OwnerId (int) bilir.
public class AppUser : IdentityUser<int>
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";

    // Satış müdürü → temsilciler (1-N, aynı tabloya kendine referans). Müdürün ekibi = ManagerId'si o olanlar.
    public int? ManagerId { get; set; }
    public AppUser? Manager { get; set; }
}
