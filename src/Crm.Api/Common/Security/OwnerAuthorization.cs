using Crm.Application.Common.Security;
using Microsoft.AspNetCore.Authorization;

namespace Crm.Api.Common.Security;

// RESOURCE-BASED AUTHORIZATION: "Bu endpoint'e girebilir mi?" değil, "BU KAYDA dokunabilir mi?" sorusu.
// Kaydı görmeden cevaplanamaz (sahibi kim?), bu yüzden [Authorize] attribute'u yetmez; servis kaydı yükledikten sonra
// IAuthorizationService.AuthorizeAsync(user, kaynak, policy) çağrılır → aşağıdaki handler karar verir.

// Yetkilendirilen kaynak: sadece sahibinin id'si yeterli (firma, fırsat, kişinin firması...)
public sealed record OwnedResource(int OwnerId);

// Policy'nin şartı: "kaynağın sahibine erişimin olmalı". İçi boş; kararı handler verir.
public sealed class OwnerRequirement : IAuthorizationRequirement;

// Karar: kural AccessScope'ta TEK yerde (Application). Handler sadece ASP.NET altyapısına bağlayan adaptör.
public sealed class OwnerAuthorizationHandler(IAccessScopeProvider scopes)
    : AuthorizationHandler<OwnerRequirement, OwnedResource>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, OwnerRequirement requirement, OwnedResource resource)
    {
        var scope = await scopes.GetAsync(CancellationToken.None);
        if (scope.Allows(resource.OwnerId))
            context.Succeed(requirement);
        // Succeed çağrılmazsa yetki reddedilir (servis 403 döner)
    }
}

// Application'ın IResourceAuthorizer'ı → ASP.NET'in IAuthorizationService'i. Application ASP.NET'i bilmez.
public sealed class ResourceAuthorizer(IAuthorizationService authorization, IHttpContextAccessor accessor) : IResourceAuthorizer
{
    public async Task<bool> CanAccessAsync(int ownerId, CancellationToken ct)
    {
        var user = accessor.HttpContext?.User;
        if (user is null)
            return false;
        var result = await authorization.AuthorizeAsync(user, new OwnedResource(ownerId), Policies.OwnsResource);
        return result.Succeeded;
    }
}
