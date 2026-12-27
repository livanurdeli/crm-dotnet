using System.Security.Claims;
using Crm.Application.Common.Security;

namespace Crm.Api.Common.Security;

// ICurrentUser'ın gerçeği: JWT'den gelen claim'leri okur. JwtBearer token'ı doğruladıktan sonra
// claim'ler HttpContext.User'a yerleşir. MapInboundClaims = false olduğu için adları token'dakiyle aynı ("sub", "role").
public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal Principal =>
        accessor.HttpContext?.User ?? throw new InvalidOperationException("HTTP isteği dışında mevcut kullanıcı okunamaz.");

    public int Id => int.TryParse(Principal.FindFirstValue("sub"), out var id)
        ? id
        : throw new InvalidOperationException("Kimliği doğrulanmamış istekte kullanıcı id'si yok.");

    public int? IdOrNull => int.TryParse(accessor.HttpContext?.User.FindFirstValue("sub"), out var id) ? id : null;

    public string Role => Principal.FindFirstValue("role") ?? "";
}
