using Crm.Application.Auditing;
using Crm.Application.Common;
using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Ownership;
using Crm.Application.Common.Paging;
using Crm.Application.Common.Results;
using Crm.Application.Common.Security;
using Crm.Domain.Entities;
using Crm.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Companies;

// İş mantığı ve veri erişimi burada; controller sadece HTTP ile ilgilenir (Single Responsibility).
// Görünürlük: listeler AccessScope ile filtrelenir, tek kayıt işlemleri IResourceAuthorizer'a sorulur (403).
public class CompanyService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IAccessScopeProvider scopes,
    IResourceAuthorizer authorizer,
    OwnerAssignment ownerAssignment,
    IUserDirectory users) : ICompanyService
{
    // Sayfalı, filtreli, sıralı liste. Her filtre sadece verildiyse sorguya eklenir: IQueryable henüz çalışmamış bir
    // sorgu tarifidir, Where/OrderBy eklemek SQL'i büyütür; ToListAsync/CountAsync'e kadar veritabanına gidilmez.
    public async Task<PagedResult<CompanyListItemResponse>> GetPageAsync(CompanyListQuery query, CancellationToken ct)
    {
        var scope = await scopes.GetAsync(ct);
        // Filtre + sıralama CompanyListFilters'ta: Excel'e aktarma (CompanyExportService) aynı kuralları kullanır.
        var companies = CompanyListFilters.ApplySort(
            CompanyListFilters.Apply(db.Companies.AsNoTracking().VisibleTo(scope), query), query.Sort);

        // İki aşamalı sayfalama ("deferred join"). Tek sorguda yazınca:
        //   SELECT ..., (SELECT count(*) FROM contacts ...), (SELECT count(*) FROM deals ...) FROM companies ORDER BY ... OFFSET 79980
        // PostgreSQL bu iki alt sorguyu ATLANAN 79.980 satırın her biri için de çalıştırır (ölçüldü: ~520 ms).
        // Önce sadece sayfadaki id'leri alıyoruz (index-only scan, alt sorgu yok), sayımları sadece o 20 firma için hesaplıyoruz.
        var total = await companies.CountAsync(ct);
        if (total == 0 || query.Skip >= total)
            return new PagedResult<CompanyListItemResponse>([], query.Page, query.PageSize, total);

        var pageIds = await companies.Skip(query.Skip).Take(query.PageSize).Select(c => c.Id).ToListAsync(ct);
        var items = await ProjectToListItem(companies.Where(c => pageIds.Contains(c.Id)), scope)   // Sıralama korunur (companies sıralı)
            .ToListAsync(ct);
        return new PagedResult<CompanyListItemResponse>(items, query.Page, query.PageSize, total);
    }

    // Keyset (cursor) pagination: "WHERE (created_at, id) < (son görülen)" + LIMIT. OFFSET yok → veritabanı atlanacak
    // satırları okumaz, (created_at DESC, id DESC) index'inde doğrudan doğru yere gider. 1. sayfa da 5000. sayfa da aynı hızda.
    // Bedeli: toplam sayı ve "sayfa 37'ye atla" yok; sadece ileri gidilir.
    public async Task<CursorPage<CompanyListItemResponse>> GetFeedAsync(CompanyFeedQuery query, CancellationToken ct)
    {
        var scope = await scopes.GetAsync(ct);
        var companies = CompanyListFilters.Filter(db.Companies.AsNoTracking().VisibleTo(scope), query.Search, query.Industry);

        if (query.Cursor is not null && KeysetCursor.TryDecode(query.Cursor, out var after))
        {
            var (t, id) = (after.CreatedAt, after.Id);
            // Mantıken "(created_at, id) < (t, id)". İlk koşul (created_at <= t) gereksiz görünür ama değil: PostgreSQL
            // "a < x OR (a = x AND ...)" biçimini index aralığına çeviremez, tüm yeni satırları filtreleyerek tarar (ölçüldü:
            // 36 ms). "created_at <= t" index'te doğrudan başlangıç noktası olur → 0.1 ms.
            companies = companies.Where(c => c.CreatedAt <= t && (c.CreatedAt < t || c.Id < id));
        }

        // Bir fazlasını iste: PageSize + 1 satır geldiyse arkasında başka sayfa var demektir (ayrı COUNT gerekmez)
        var rows = await ProjectToListItem(
                companies.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id).Take(query.PageSize + 1), scope)
            .ToListAsync(ct);

        var hasMore = rows.Count > query.PageSize;
        var items = hasMore ? rows[..query.PageSize] : rows;
        var next = hasMore ? new KeysetCursor(items[^1].CreatedAt, items[^1].Id).Encode() : null;
        return new CursorPage<CompanyListItemResponse>(items, next);
    }

    // Projection: entity yüklenmez, sadece gereken kolonlar + iki COUNT alt sorgusu → TEK SQL (N+1 yok).
    private static IQueryable<CompanyListItemResponse> ProjectToListItem(IQueryable<Company> companies, AccessScope scope)
    {
        var all = scope.All;
        var ownerIds = scope.OwnerIds;
        return companies.Select(c => new CompanyListItemResponse(
            c.Id,
            c.Name,
            c.Industry,
            c.Phone,
            c.OwnerId,
            c.Contacts.Count(),
            c.Deals.Count(d => d.Stage != DealStage.Won && d.Stage != DealStage.Lost   // Açık = kapanmamış
                               && (all || ownerIds.Contains(d.OwnerId))),            // ve görebildiğim
            c.CreatedAt));
    }

    public async Task<Result<CompanyDetailResponse>> GetByIdAsync(int id, CancellationToken ct)
    {
        var scope = await scopes.GetAsync(ct);
        var all = scope.All;
        var ownerIds = scope.OwnerIds;

        // Firma + kişileri + açık fırsatları, tek sorguda (LEFT JOIN'ler).
        var company = await db.Companies
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CompanyDetailResponse(
                c.Id, c.Name, c.Industry, c.TaxNumber, c.Phone, c.Address, c.OwnerId, c.CreatedAt,
                c.Contacts
                    .OrderBy(x => x.LastName).ThenBy(x => x.FirstName)
                    .Select(x => new CompanyContactItem(x.Id, x.FirstName + " " + x.LastName, x.Title, x.Email, x.Phone))
                    .ToList(),
                c.Deals
                    .Where(d => d.Stage != DealStage.Won && d.Stage != DealStage.Lost && (all || ownerIds.Contains(d.OwnerId)))
                    .OrderBy(d => d.ExpectedCloseDate)
                    .Select(d => new CompanyDealItem(d.Id, d.Title, d.Amount, d.Currency, d.Stage, d.ExpectedCloseDate, d.OwnerId))
                    .ToList()))
            // Tek SQL: bu Infrastructure'da varsayılan olarak ayarlı (UseQuerySplittingBehavior(SingleQuery)).
            // İki koleksiyon tek sorguda JOIN'lenince satırlar çarpılır ("cartesian explosion"); tek firma için küçük.
            .FirstOrDefaultAsync(ct);

        if (company is null)
            return Error.NotFound("Firma", id);
        if (!await authorizer.CanAccessAsync(company.OwnerId, ct))
            return Error.Forbidden();               // Var ama senin değil → 403 (roadmap: "yetkisiz erişimde 403")
        return company;
    }

    public async Task<Result<CompanyResponse>> CreateAsync(CreateCompanyRequest request, CancellationToken ct)
    {
        var taxNumber = request.TaxNumber.NullIfWhiteSpace();
        if (await CheckTaxNumberIsFreeAsync(taxNumber, exceptId: null, ct) is { } error)
            return error;

        var company = new Company
        {
            Name = request.Name.Trim(),
            Industry = request.Industry.NullIfWhiteSpace(),
            TaxNumber = taxNumber,
            Phone = request.Phone.NullIfWhiteSpace(),
            Address = request.Address.NullIfWhiteSpace(),
            OwnerId = currentUser.Id            // Oluşturan kişi sahibi olur; başkasına atamak için PUT .../owner
            // CreatedAt/CreatedBy: AuditInterceptor doldurur (Adım 10)
        };

        db.Companies.Add(company);
        await db.SaveChangesAsync(ct);          // INSERT; üretilen Id company.Id'ye yazılır
        return CompanyResponse.FromEntity(company);
    }

    public async Task<Result> UpdateAsync(int id, UpdateCompanyRequest request, CancellationToken ct)
    {
        var company = await db.Companies.FindAsync([id], ct);   // İzlenen (tracked) nesne
        if (company is null)
            return Error.NotFound("Firma", id);
        if (!await authorizer.CanAccessAsync(company.OwnerId, ct))
            return Error.Forbidden();

        var taxNumber = request.TaxNumber.NullIfWhiteSpace();
        if (await CheckTaxNumberIsFreeAsync(taxNumber, exceptId: id, ct) is { } error)
            return error;

        company.Name = request.Name.Trim();     // Change tracker hangi alanların değiştiğini fark eder
        company.Industry = request.Industry.NullIfWhiteSpace();
        company.TaxNumber = taxNumber;
        company.Phone = request.Phone.NullIfWhiteSpace();
        company.Address = request.Address.NullIfWhiteSpace();

        await db.SaveChangesAsync(ct);          // Sadece değişen kolonlar için UPDATE
        return Result.Success();
    }

    public async Task<Result> AssignOwnerAsync(int id, AssignOwnerRequest request, CancellationToken ct)
    {
        var company = await db.Companies.FindAsync([id], ct);
        if (company is null)
            return Error.NotFound("Firma", id);
        if (!await authorizer.CanAccessAsync(company.OwnerId, ct))      // Önce kaydın şu anki hâline yetkin olmalı
            return Error.Forbidden();
        if (await ownerAssignment.CheckNewOwnerAsync(request.OwnerId, ct) is { } error)
            return error;

        company.OwnerId = request.OwnerId;
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct)
    {
        var ownerId = await db.Companies.Where(c => c.Id == id).Select(c => (int?)c.OwnerId).FirstOrDefaultAsync(ct);
        if (ownerId is null)
            return Error.NotFound("Firma", id);
        if (!await authorizer.CanAccessAsync(ownerId.Value, ct))
            return Error.Forbidden();

        // İş kuralı: fırsatı olan firma silinemez (DB tarafında da RESTRICT)
        var dealCount = await db.Deals.CountAsync(d => d.CompanyId == id, ct);
        if (dealCount > 0)
            return Error.Conflict($"Bu firmanın {dealCount} fırsatı var; önce fırsatları silin.");

        // Soft delete (Adım 10): Remove → AuditInterceptor bunu "is_deleted = true" UPDATE'ine çevirir ve audit log yazar.
        // Veritabanındaki ON DELETE CASCADE artık devreye girmez (satır silinmiyor); kişileri ve aktiviteleri biz işaretliyoruz.
        // AYNI DeletedAt değeriyle: çöp kutusundan firma geri getirilince "onunla birlikte silinenler" bu sayede bulunur.
        // ExecuteUpdate toplu ve tek SQL ama interceptor'ı atlar (bu satırlar için audit yok, firma kaydı loglanır).
        var company = await db.Companies.FirstAsync(c => c.Id == id, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.Companies.Remove(company);
        await db.SaveChangesAsync(ct);
        var deletedAt = company.DeletedAt;
        var deletedBy = company.DeletedBy;
        await db.Contacts.Where(c => c.CompanyId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true).SetProperty(c => c.DeletedAt, deletedAt).SetProperty(c => c.DeletedBy, deletedBy), ct);
        await db.Activities.Where(a => a.CompanyId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsDeleted, true).SetProperty(a => a.DeletedAt, deletedAt).SetProperty(a => a.DeletedBy, deletedBy), ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    // GET /api/companies/{id}/history — kim, ne zaman, hangi alanı neyden neye değiştirdi.
    // Silinmiş firmanın geçmişi de görülebilsin diye sahip bilgisi IgnoreQueryFilters ile okunur.
    public async Task<Result<IReadOnlyList<AuditEntryResponse>>> GetHistoryAsync(int id, CancellationToken ct)
    {
        var ownerId = await db.Companies.IgnoreQueryFilters().Where(c => c.Id == id).Select(c => (int?)c.OwnerId).FirstOrDefaultAsync(ct);
        if (ownerId is null)
            return Error.NotFound("Firma", id);
        if (!await authorizer.CanAccessAsync(ownerId.Value, ct))
            return Error.Forbidden();
        var history = await db.GetHistoryAsync(users, nameof(Company), id, ct);
        return Result<IReadOnlyList<AuditEntryResponse>>.From(history);
    }

    private async Task<Error?> CheckTaxNumberIsFreeAsync(string? taxNumber, int? exceptId, CancellationToken ct)
    {
        if (taxNumber is null)
            return null;
        // Not: başka temsilcinin firmasıyla çakışsa bile söylüyoruz; aynı vergi no iki kez girilmemeli
        return await db.Companies.AnyAsync(c => c.TaxNumber == taxNumber && c.Id != exceptId, ct)
            ? Error.Conflict($"{taxNumber} vergi numaralı bir firma zaten var.")
            : null;
    }
}
