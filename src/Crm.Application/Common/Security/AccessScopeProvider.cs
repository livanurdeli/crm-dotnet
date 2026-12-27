namespace Crm.Application.Common.Security;

// Görünürlük kuralının TEK tanımı. Scoped kaydedilir: aynı istek içinde birden çok kez sorulursa
// müdürün ekibini veritabanından bir kez okur (cache), sonraki çağrılar bellekten döner.
public sealed class AccessScopeProvider(ICurrentUser currentUser, IUserDirectory users) : IAccessScopeProvider
{
    private AccessScope? _cached;

    public async Task<AccessScope> GetAsync(CancellationToken ct)
    {
        if (_cached is not null)
            return _cached;

        _cached = currentUser.Role switch
        {
            Roles.Admin => AccessScope.Everything,
            Roles.SalesManager => new AccessScope(false,
                [currentUser.Id, .. await users.GetTeamMemberIdsAsync(currentUser.Id, ct)]),
            _ => new AccessScope(false, [currentUser.Id])   // SalesRep (veya bilinmeyen rol): en dar kapsam
        };
        return _cached;
    }
}
