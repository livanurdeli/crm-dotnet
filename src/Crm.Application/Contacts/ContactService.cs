using Crm.Application.Common;
using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Paging;
using Crm.Application.Common.Results;
using Crm.Application.Common.Security;
using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Contacts;

// Kişinin kendi sahibi yok: bağlı olduğu FİRMANIN sahibine göre görünür/düzenlenir.
public class ContactService(IAppDbContext db, IAccessScopeProvider scopes, IResourceAuthorizer authorizer) : IContactService
{
    public async Task<PagedResult<ContactResponse>> GetPageAsync(ContactListQuery query, CancellationToken ct)
    {
        var contacts = await VisibleContactsAsync(ct);
        if (query.CompanyId is { } companyId)
            contacts = contacts.Where(c => c.CompanyId == companyId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = SearchPattern.Contains(query.Search);
            contacts = contacts.Where(c =>
                EF.Functions.Like((c.FirstName + " " + c.LastName).ToLower(), pattern, SearchPattern.EscapeChar)
                || EF.Functions.Like(c.Email!.ToLower(), pattern, SearchPattern.EscapeChar));
        }

        var (field, descending) = PageQueryRules.ParseSort(query.Sort, "lastName");
        contacts = (field, descending) switch
        {
            ("createdat", false) => contacts.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id),
            ("createdat", true) => contacts.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id),
            (_, true) => contacts.OrderByDescending(c => c.LastName).ThenByDescending(c => c.FirstName).ThenByDescending(c => c.Id),
            _ => contacts.OrderBy(c => c.LastName).ThenBy(c => c.FirstName).ThenBy(c => c.Id)
        };
        return await contacts.Select(ContactResponse.Projection).ToPagedResultAsync(query, ct);   // Firma adı için JOIN; tek sorgu
    }

    public async Task<Result<IReadOnlyList<ContactResponse>>> GetByCompanyAsync(int companyId, CancellationToken ct)
    {
        if (await db.CheckCompanyRouteAsync(companyId, authorizer, ct) is { } error)
            return error;                                   // Firma yoksa 404, senin değilse 403

        var contacts = await db.Contacts
            .AsNoTracking()
            .Where(c => c.CompanyId == companyId)
            .OrderBy(c => c.LastName).ThenBy(c => c.FirstName)
            .Select(ContactResponse.Projection)
            .ToListAsync(ct);
        return contacts;
    }

    public async Task<Result<ContactResponse>> GetByIdAsync(int id, CancellationToken ct)
    {
        if (await CheckAccessAsync(id, ct) is { } error)
            return error;

        return await db.Contacts
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(ContactResponse.Projection)
            .FirstAsync(ct);                                // Var olduğunu az önce doğruladık
    }

    public async Task<Result<ContactResponse>> CreateAsync(CreateContactRequest request, CancellationToken ct)
    {
        if (await db.CheckCompanyReferenceAsync(request.CompanyId, authorizer, ct) is { } error)
            return error;

        var contact = new Contact
        {
            CompanyId = request.CompanyId,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Title = request.Title.NullIfWhiteSpace(),
            Email = request.Email.NullIfWhiteSpace(),
            Phone = request.Phone.NullIfWhiteSpace()
            // CreatedAt/CreatedBy: AuditInterceptor doldurur (TimeProvider ile; DateTime.UtcNow test edilemez)
        };
        db.Contacts.Add(contact);
        await db.SaveChangesAsync(ct);

        // Yanıtta firma adı da var; projection ile tekrar okuyoruz (1 ek hafif sorgu)
        return await GetByIdAsync(contact.Id, ct);
    }

    public async Task<Result> UpdateAsync(int id, UpdateContactRequest request, CancellationToken ct)
    {
        if (await CheckAccessAsync(id, ct) is { } error)
            return error;

        var contact = await db.Contacts.FirstAsync(c => c.Id == id, ct);
        contact.FirstName = request.FirstName.Trim();
        contact.LastName = request.LastName.Trim();
        contact.Title = request.Title.NullIfWhiteSpace();
        contact.Email = request.Email.NullIfWhiteSpace();
        contact.Phone = request.Phone.NullIfWhiteSpace();
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct)
    {
        if (await CheckAccessAsync(id, ct) is { } error)
            return error;
        // Soft delete: Remove → interceptor UPDATE'e çevirir (is_deleted = true) ve audit log yazar
        var entity = await db.Contacts.FirstAsync(x => x.Id == id, ct);
        db.Contacts.Remove(entity);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    // Kişi var mı (404) ve firmasının sahibine erişimim var mı (403)?
    private async Task<Error?> CheckAccessAsync(int id, CancellationToken ct)
    {
        var companyOwnerId = await db.Contacts
            .Where(c => c.Id == id)
            .Select(c => (int?)c.Company.OwnerId)
            .FirstOrDefaultAsync(ct);
        if (companyOwnerId is null)
            return Error.NotFound("Kişi", id);
        return await authorizer.CanAccessAsync(companyOwnerId.Value, ct) ? null : Error.Forbidden();
    }

    // Koşul C#'ta kurulur (admin'e filtre yok): "WHERE @all OR ..." parametreli OR'u PostgreSQL'in planlaması zordur
    // (bkz. QueryableSecurityExtensions.VisibleTo). ActivityService de aynı kalıbı kullanır.
    private async Task<IQueryable<Contact>> VisibleContactsAsync(CancellationToken ct)
    {
        var scope = await scopes.GetAsync(ct);
        var contacts = db.Contacts.AsNoTracking();
        if (scope.All)
            return contacts;
        var ownerIds = scope.OwnerIds;
        return contacts.Where(c => ownerIds.Contains(c.Company.OwnerId));
    }
}
