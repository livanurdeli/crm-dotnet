using Crm.Application.Common.Security;
using Crm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crm.Infrastructure.Identity;

public sealed class UserDirectory(CrmDbContext db) : IUserDirectory
{
    public Task<int[]> GetTeamMemberIdsAsync(int managerId, CancellationToken ct) =>
        db.Users.Where(u => u.ManagerId == managerId).Select(u => u.Id).ToArrayAsync(ct);

    public Task<bool> ExistsAsync(int userId, CancellationToken ct) =>
        db.Users.AnyAsync(u => u.Id == userId, ct);

    public async Task<IReadOnlyDictionary<int, string>> GetDisplayNamesAsync(int[] userIds, CancellationToken ct)
    {
        if (userIds.Length == 0)
            return new Dictionary<int, string>();
        return await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FirstName + " " + u.LastName, ct);
    }

    public async Task<IReadOnlyDictionary<int, UserContact>> GetContactsAsync(int[] userIds, CancellationToken ct)
    {
        if (userIds.Length == 0)
            return new Dictionary<int, UserContact>();
        return await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new UserContact(u.Id, u.FirstName + " " + u.LastName, u.Email, u.ManagerId), ct);
    }
}
