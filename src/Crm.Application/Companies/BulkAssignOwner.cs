using System.Text.Json;
using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Ownership;
using Crm.Application.Common.Results;
using Crm.Application.Common.Security;
using Crm.Domain.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Companies;

public record BulkAssignOwnerRequest(int[] CompanyIds, int OwnerId);
public record BulkAssignOwnerResponse(int Updated);

public class BulkAssignOwnerRequestValidator : AbstractValidator<BulkAssignOwnerRequest>
{
    public BulkAssignOwnerRequestValidator()
    {
        RuleFor(x => x.CompanyIds).NotEmpty();
        RuleFor(x => x.CompanyIds.Length).LessThanOrEqualTo(5000).When(x => x.CompanyIds is not null);
        RuleFor(x => x.OwnerId).GreaterThan(0);
    }
}

public interface ICompanyBulkService
{
    Task<Result<BulkAssignOwnerResponse>> AssignOwnerAsync(BulkAssignOwnerRequest request, CancellationToken ct);
}

// Toplu sahip değiştirme: ExecuteUpdate ile TEK bir "UPDATE companies SET owner_id = ... WHERE id = ANY(...)" sorgusu.
// 5.000 firmayı tek tek yükleyip SaveChanges yapmak 5.000 nesne + 5.000 UPDATE demek; ExecuteUpdate hiç nesne yüklemez.
// BEDELİ: change tracker'ı ve interceptor'ları ATLAR → AuditInterceptor çalışmaz, UpdatedAt/UpdatedBy dolmaz.
// Bu yüzden audit kayıtlarını burada elle yazıyoruz (aynı transaction'da).
public sealed class CompanyBulkService(
    IAppDbContext db, ICurrentUser currentUser, IAccessScopeProvider scopes, OwnerAssignment ownerAssignment, TimeProvider clock)
    : ICompanyBulkService
{
    public async Task<Result<BulkAssignOwnerResponse>> AssignOwnerAsync(BulkAssignOwnerRequest request, CancellationToken ct)
    {
        if (await ownerAssignment.CheckNewOwnerAsync(request.OwnerId, ct) is { } error)
            return error;

        var scope = await scopes.GetAsync(ct);
        var ids = request.CompanyIds.Distinct().ToArray();
        var newOwner = request.OwnerId;
        // Sadece görebildiğim ve sahibi gerçekten değişecek firmalar (müdür başka ekibin firmasını atayamaz)
        var targets = db.Companies.VisibleTo(scope).Where(c => ids.Contains(c.Id) && c.OwnerId != newOwner);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var before = await targets.Select(c => new { c.Id, c.OwnerId }).ToListAsync(ct);   // Audit için eski değerler
        var now = clock.GetUtcNow().UtcDateTime;
        var userId = currentUser.Id;
        var updated = await targets.ExecuteUpdateAsync(s => s
            .SetProperty(c => c.OwnerId, newOwner)
            .SetProperty(c => c.UpdatedAt, now)
            .SetProperty(c => c.UpdatedBy, userId), ct);

        db.AuditLogs.AddRange(before.Select(b => new AuditLog
        {
            EntityType = nameof(Company), EntityId = b.Id.ToString(), Action = "Updated",
            Changes = JsonSerializer.Serialize(new Dictionary<string, object> { ["OwnerId"] = new { old = b.OwnerId, @new = newOwner } }),
            UserId = userId, Timestamp = now
        }));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new BulkAssignOwnerResponse(updated);
    }
}
