namespace Crm.Application.Common.Security;

// İsteği yapan kullanıcı. Application HttpContext'i bilmez; Api katmanı bunu JWT'deki claim'lerden doldurur
// (Crm.Api/Common/Security/CurrentUser.cs). Testte sahte bir ICurrentUser verilebilir.
public interface ICurrentUser
{
    int Id { get; }             // Giriş yapılmamışsa exception (HTTP isteği içinde kullanılır)
    int? IdOrNull { get; }      // Arka plan işleri ve audit için: HTTP isteği/oturum yoksa null
    string Role { get; }
}
