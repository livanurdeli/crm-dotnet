using Crm.Application.Common.Results;
using Crm.Application.Common.Security;

namespace Crm.Application.Common.Ownership;

// Yeni sahibin geçerli olup olmadığına karar verir. Firma ve fırsat servisleri ortak kullanır.
public sealed class OwnerAssignment(ICurrentUser currentUser, IAccessScopeProvider scopes, IUserDirectory users)
{
    public async Task<Error?> CheckNewOwnerAsync(int newOwnerId, CancellationToken ct)
    {
        // Api'deki "CanAssignOwner" policy temsilciyi zaten durdurur; burada da kontrol ediyoruz (defense in depth):
        // servis başka bir yerden (ör. ileride bir arka plan işi) çağrılsa bile kural delinmesin.
        if (currentUser.Role == Roles.SalesRep)
            return Error.Forbidden("Kayıt sahibini sadece müdür veya admin değiştirebilir.");

        if (!await users.ExistsAsync(newOwnerId, ct))
            return Error.BusinessRule($"Kullanıcı bulunamadı (id: {newOwnerId}).");

        // Müdür sadece kendine veya ekibine atayabilir; admin herkese
        var scope = await scopes.GetAsync(ct);
        return scope.Allows(newOwnerId)
            ? null
            : Error.BusinessRule($"Kullanıcı (id: {newOwnerId}) ekibinizde değil.");
    }
}
