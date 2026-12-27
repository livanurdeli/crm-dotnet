namespace Crm.Application.Common.Security;

public interface IAccessScopeProvider
{
    Task<AccessScope> GetAsync(CancellationToken ct);
}
