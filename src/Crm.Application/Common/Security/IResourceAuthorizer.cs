namespace Crm.Application.Common.Security;

// Tek bir kayda (firma, fırsat...) erişim kontrolü: "Sahibi ownerId olan kayda bu kullanıcı dokunabilir mi?"
// Api katmanı bunu ASP.NET Core'un resource-based authorization altyapısıyla (IAuthorizationService +
// IAuthorizationHandler) gerçekleştirir; handler da kararı AccessScope'a sorar.
public interface IResourceAuthorizer
{
    Task<bool> CanAccessAsync(int ownerId, CancellationToken ct);
}
