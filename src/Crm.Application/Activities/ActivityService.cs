using Crm.Application.Common;
using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Paging;
using Crm.Application.Common.Results;
using Crm.Application.Common.Security;
using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Activities;

// Aktivitenin kendi sahibi yok: bağlı olduğu FİRMANIN sahibine göre görünür/düzenlenir (kişilerde olduğu gibi).
public class ActivityService(IAppDbContext db, IAccessScopeProvider scopes, IResourceAuthorizer authorizer) : IActivityService
{
    public async Task<PagedResult<ActivityResponse>> GetPageAsync(ActivityListQuery query, CancellationToken ct)
    {
        var scope = await scopes.GetAsync(ct);
        var activities = db.Activities.AsNoTracking();
        if (!scope.All)
        {
            var ownerIds = scope.OwnerIds;
            activities = activities.Where(a => ownerIds.Contains(a.Company.OwnerId));
        }
        if (query.Type is { } type)
            activities = activities.Where(a => a.Type == type);
        if (query.IsCompleted is { } completed)
            activities = activities.Where(a => a.IsCompleted == completed);
        if (query.DueFrom is { } from)
        {
            var fromUtc = from.ToUniversalTime();
            activities = activities.Where(a => a.DueAt >= fromUtc);
        }
        if (query.DueTo is { } to)
        {
            var toUtc = to.ToUniversalTime();
            activities = activities.Where(a => a.DueAt <= toUtc);
        }
        if (query.CompanyId is { } companyId)
            activities = activities.Where(a => a.CompanyId == companyId);
        if (query.DealId is { } dealId)
            activities = activities.Where(a => a.DealId == dealId);

        var (field, descending) = PageQueryRules.ParseSort(query.Sort, "dueAt");
        activities = (field, descending) switch
        {
            ("createdat", false) => activities.OrderBy(a => a.CreatedAt).ThenBy(a => a.Id),
            ("createdat", true) => activities.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id),
            (_, true) => activities.OrderByDescending(a => a.DueAt).ThenByDescending(a => a.Id),
            _ => activities.OrderBy(a => a.DueAt).ThenBy(a => a.Id)
        };
        return await activities.Select(ActivityResponse.Projection).ToPagedResultAsync(query, ct);
    }

    public async Task<Result<IReadOnlyList<ActivityResponse>>> GetByCompanyAsync(int companyId, CancellationToken ct)
    {
        if (await db.CheckCompanyRouteAsync(companyId, authorizer, ct) is { } error)
            return error;

        var activities = await db.Activities
            .AsNoTracking()
            .Where(a => a.CompanyId == companyId)
            .OrderBy(a => a.DueAt).ThenBy(a => a.Id)
            .Select(ActivityResponse.Projection)            // Sadece gereken kolonlar (diğer listelerdeki gibi)
            .ToListAsync(ct);
        return activities;
    }

    public async Task<Result<ActivityResponse>> GetByIdAsync(int id, CancellationToken ct)
    {
        var activity = await db.Activities.AsNoTracking().Include(a => a.Company).FirstOrDefaultAsync(a => a.Id == id, ct);
        if (activity is null)
            return Error.NotFound("Aktivite", id);
        if (!await authorizer.CanAccessAsync(activity.Company.OwnerId, ct))
            return Error.Forbidden();
        return ActivityResponse.FromEntity(activity);
    }

    public async Task<Result<ActivityResponse>> CreateAsync(CreateActivityRequest request, CancellationToken ct)
    {
        if (await db.CheckCompanyReferenceAsync(request.CompanyId, authorizer, ct) is { } companyError)
            return companyError;
        if (await db.CheckContactInCompanyAsync(request.ContactId, request.CompanyId, ct) is { } contactError)
            return contactError;
        if (await db.CheckDealInCompanyAsync(request.DealId, request.CompanyId, ct) is { } dealError)
            return dealError;

        var activity = new Activity
        {
            CompanyId = request.CompanyId,
            ContactId = request.ContactId,
            DealId = request.DealId,
            Type = request.Type!.Value,
            Subject = request.Subject.Trim(),
            Notes = request.Notes.NullIfWhiteSpace(),
            DueAt = request.DueAt.ToUniversalTime(),    // "+03:00" ile geldiyse UTC'ye çevir; zaten UTC ise değişmez
            IsCompleted = false
            // CreatedAt/CreatedBy: AuditInterceptor doldurur
        };
        db.Activities.Add(activity);
        await db.SaveChangesAsync(ct);
        return ActivityResponse.FromEntity(activity);
    }

    public async Task<Result> UpdateAsync(int id, UpdateActivityRequest request, CancellationToken ct)
    {
        var activity = await db.Activities.Include(a => a.Company).FirstOrDefaultAsync(a => a.Id == id, ct);
        if (activity is null)
            return Error.NotFound("Aktivite", id);
        if (!await authorizer.CanAccessAsync(activity.Company.OwnerId, ct))
            return Error.Forbidden();
        if (await db.CheckContactInCompanyAsync(request.ContactId, activity.CompanyId, ct) is { } contactError)
            return contactError;
        if (await db.CheckDealInCompanyAsync(request.DealId, activity.CompanyId, ct) is { } dealError)
            return dealError;

        activity.ContactId = request.ContactId;
        activity.DealId = request.DealId;
        activity.Type = request.Type!.Value;
        activity.Subject = request.Subject.Trim();
        activity.Notes = request.Notes.NullIfWhiteSpace();
        activity.DueAt = request.DueAt.ToUniversalTime();
        activity.IsCompleted = request.IsCompleted;
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct)
    {
        var companyOwnerId = await db.Activities
            .Where(a => a.Id == id)
            .Select(a => (int?)a.Company.OwnerId)
            .FirstOrDefaultAsync(ct);
        if (companyOwnerId is null)
            return Error.NotFound("Aktivite", id);
        if (!await authorizer.CanAccessAsync(companyOwnerId.Value, ct))
            return Error.Forbidden();
        // Soft delete: Remove → interceptor UPDATE'e çevirir (is_deleted = true) ve audit log yazar
        var entity = await db.Activities.FirstAsync(x => x.Id == id, ct);
        db.Activities.Remove(entity);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }
}
