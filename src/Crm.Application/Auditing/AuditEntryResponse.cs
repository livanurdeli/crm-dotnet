using System.Globalization;
using System.Text.Json;
using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Security;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Auditing;

// GET /api/companies/{id}/history satırı. Changes veritabanındaki JSON'un kendisi:
// { "Name": { "old": "Eski A.Ş.", "new": "Yeni A.Ş." } }
public record AuditEntryResponse(long Id, string Action, DateTime Timestamp, int? UserId, string? UserName, JsonElement Changes);

public static class AuditQueries
{
    // Bir kaydın değişiklik geçmişi, en yeni önce. Kullanıcı adları ayrı bir sorguyla (Identity tabloları Infrastructure'da).
    public static async Task<IReadOnlyList<AuditEntryResponse>> GetHistoryAsync(
        this IAppDbContext db, IUserDirectory users,
        string entityType, int entityId, CancellationToken ct)
    {
        var key = entityId.ToString(CultureInfo.InvariantCulture);
        var logs = await db.AuditLogs.AsNoTracking()
            .Where(a => a.EntityType == entityType && a.EntityId == key)
            .OrderByDescending(a => a.Timestamp).ThenByDescending(a => a.Id)
            .ToListAsync(ct);

        var names = await users.GetDisplayNamesAsync(logs.Where(l => l.UserId is not null).Select(l => l.UserId!.Value).Distinct().ToArray(), ct);
        return logs.Select(l => new AuditEntryResponse(
            l.Id, l.Action, l.Timestamp, l.UserId,
            l.UserId is { } uid && names.TryGetValue(uid, out var name) ? name : null,
            JsonDocument.Parse(l.Changes).RootElement.Clone())).ToList();
    }
}
