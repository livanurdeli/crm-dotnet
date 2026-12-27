using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Paging;
using Crm.Application.Common.Results;
using Crm.Application.Common.Security;
using Crm.Domain.Common;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Trash;

public record TrashItemResponse(string Type, int Id, string Name, DateTime? DeletedAt, int? DeletedBy);

// GET /api/trash?type=companies&page=1
public sealed class TrashQuery : PageQuery
{
    public string Type { get; init; } = "companies";
}

public class TrashQueryValidator : AbstractValidator<TrashQuery>
{
    public TrashQueryValidator()
    {
        this.AddPagingRules([]);
        RuleFor(x => x.Type).Must(t => TrashService.Types.Contains(t))
            .WithMessage($"Tür şunlardan biri olmalı: {string.Join(", ", TrashService.Types)}.");
    }
}

public interface ITrashService
{
    Task<PagedResult<TrashItemResponse>> GetPageAsync(TrashQuery query, CancellationToken ct);
    Task<Result> RestoreAsync(string type, int id, CancellationToken ct);
}

// Çöp kutusu (sadece Admin): silinmiş kayıtları listeler ve geri getirir.
// IgnoreQueryFilters(): global "is_deleted = false" filtresini bu sorgu için kapatır.
public class TrashService(IAppDbContext db, ICurrentUser currentUser) : ITrashService
{
    public static readonly string[] Types = ["companies", "contacts", "deals", "activities", "leads"];

    public async Task<PagedResult<TrashItemResponse>> GetPageAsync(TrashQuery query, CancellationToken ct)
    {
        IQueryable<TrashItemResponse> items = query.Type switch
        {
            "contacts" => db.Contacts.IgnoreQueryFilters().Where(x => x.IsDeleted)
                .OrderByDescending(x => x.DeletedAt).ThenByDescending(x => x.Id)
                .Select(x => new TrashItemResponse("contacts", x.Id, x.FirstName + " " + x.LastName, x.DeletedAt, x.DeletedBy)),
            "deals" => db.Deals.IgnoreQueryFilters().Where(x => x.IsDeleted)
                .OrderByDescending(x => x.DeletedAt).ThenByDescending(x => x.Id)
                .Select(x => new TrashItemResponse("deals", x.Id, x.Title, x.DeletedAt, x.DeletedBy)),
            "activities" => db.Activities.IgnoreQueryFilters().Where(x => x.IsDeleted)
                .OrderByDescending(x => x.DeletedAt).ThenByDescending(x => x.Id)
                .Select(x => new TrashItemResponse("activities", x.Id, x.Subject, x.DeletedAt, x.DeletedBy)),
            "leads" => db.Leads.IgnoreQueryFilters().Where(x => x.IsDeleted)
                .OrderByDescending(x => x.DeletedAt).ThenByDescending(x => x.Id)
                .Select(x => new TrashItemResponse("leads", x.Id, x.FirstName + " " + x.LastName + " (" + x.CompanyName + ")", x.DeletedAt, x.DeletedBy)),
            _ => db.Companies.IgnoreQueryFilters().Where(x => x.IsDeleted)
                .OrderByDescending(x => x.DeletedAt).ThenByDescending(x => x.Id)
                .Select(x => new TrashItemResponse("companies", x.Id, x.Name, x.DeletedAt, x.DeletedBy))
        };
        // Sıralama Select'ten ÖNCE (her dalda): EF, constructor'la oluşturulan DTO'nun alanına göre ORDER BY'ı SQL'e çeviremez
        return await items.ToPagedResultAsync(query, ct);
    }

    public async Task<Result> RestoreAsync(string type, int id, CancellationToken ct)
    {
        if (currentUser.Role != Roles.Admin)        // Controller'da AdminOnly policy de var (defense in depth)
            return Error.Forbidden();

        switch (type)
        {
            case "companies":
            {
                var company = await db.Companies.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == id && c.IsDeleted, ct);
                if (company is null)
                    return Error.NotFound("Silinmiş firma", id);
                // Silindikten sonra aynı vergi numarasıyla yeni firma açılmış olabilir (kısmi unique index buna izin verir)
                if (company.TaxNumber is { } tax && await db.Companies.AnyAsync(c => c.TaxNumber == tax, ct))
                    return Error.Conflict($"{tax} vergi numaralı başka bir firma var; geri getirilemez.");

                var deletedAt = company.DeletedAt;
                await using var transaction = await db.Database.BeginTransactionAsync(ct);
                company.Restore();
                await db.SaveChangesAsync(ct);      // Audit: "Restored"
                // Firmayla BİRLİKTE silinen (aynı DeletedAt) kişi ve aktiviteleri de geri getir; daha önce ayrıca silinmiş olanlar silinmiş kalır
                await db.Contacts.IgnoreQueryFilters().Where(c => c.CompanyId == id && c.IsDeleted && c.DeletedAt == deletedAt)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, false).SetProperty(c => c.DeletedAt, (DateTime?)null).SetProperty(c => c.DeletedBy, (int?)null), ct);
                await db.Activities.IgnoreQueryFilters().Where(a => a.CompanyId == id && a.IsDeleted && a.DeletedAt == deletedAt)
                    .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsDeleted, false).SetProperty(a => a.DeletedAt, (DateTime?)null).SetProperty(a => a.DeletedBy, (int?)null), ct);
                await transaction.CommitAsync(ct);
                return Result.Success();
            }
            case "contacts":
            {
                var contact = await db.Contacts.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == id && c.IsDeleted, ct);
                if (contact is null)
                    return Error.NotFound("Silinmiş kişi", id);
                return await RestoreChildAsync(contact, contact.CompanyId, ct);
            }
            case "deals":
            {
                var deal = await db.Deals.IgnoreQueryFilters().FirstOrDefaultAsync(d => d.Id == id && d.IsDeleted, ct);
                if (deal is null)
                    return Error.NotFound("Silinmiş fırsat", id);
                return await RestoreChildAsync(deal, deal.CompanyId, ct);
            }
            case "activities":
            {
                var activity = await db.Activities.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.Id == id && a.IsDeleted, ct);
                if (activity is null)
                    return Error.NotFound("Silinmiş aktivite", id);
                return await RestoreChildAsync(activity, activity.CompanyId, ct);
            }
            case "leads":
            {
                var lead = await db.Leads.IgnoreQueryFilters().FirstOrDefaultAsync(l => l.Id == id && l.IsDeleted, ct);
                if (lead is null)
                    return Error.NotFound("Silinmiş lead", id);
                lead.Restore();
                await db.SaveChangesAsync(ct);
                return Result.Success();
            }
            default:
                return Error.NotFound("Tür", type);
        }
    }

    // Kişi/fırsat/aktivite: firması silinmişse önce firma geri getirilmeli (yetim kayıt oluşmasın)
    private async Task<Result> RestoreChildAsync(SoftDeletableEntity entity, int companyId, CancellationToken ct)
    {
        if (!await db.Companies.AnyAsync(c => c.Id == companyId, ct))
            return Error.BusinessRule($"Bağlı olduğu firma (id: {companyId}) silinmiş; önce firmayı geri getirin.");
        entity.Restore();
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }
}
