using Crm.Application.Common;
using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Ownership;
using Crm.Application.Common.Paging;
using Crm.Application.Common.Results;
using Crm.Application.Common.Security;
using Crm.Application.Common.Time;
using Crm.Domain.Entities;
using Crm.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Deals;

// Fırsatın KENDİ sahibi var (OwnerId); görünürlük ona göre. Fırsat açmak için firmaya erişimin olmalı.
public class DealService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IAccessScopeProvider scopes,
    IResourceAuthorizer authorizer,
    OwnerAssignment ownerAssignment,
    TimeProvider clock) : IDealService
{
    // Fırsat listesi: aşama, tutar aralığı, para birimi, kapanış tarihi, sahip, firma ve başlık filtreleri.
    public async Task<PagedResult<DealResponse>> GetPageAsync(DealListQuery query, CancellationToken ct)
    {
        var scope = await scopes.GetAsync(ct);
        var deals = db.Deals.AsNoTracking().VisibleTo(scope);

        if (query.Stage is { Length: > 0 } stages)
            deals = deals.Where(d => stages.Contains(d.Stage));                 // stage = ANY(@stages)
        if (query.IsOpen is { } isOpen)
            deals = isOpen
                ? deals.Where(d => d.Stage != DealStage.Won && d.Stage != DealStage.Lost)
                : deals.Where(d => d.Stage == DealStage.Won || d.Stage == DealStage.Lost);
        if (query.IsOverdue is { } overdue)
            deals = deals.Where(d => d.IsOverdue == overdue);
        if (query.MinAmount is { } min)
            deals = deals.Where(d => d.Amount >= min);
        if (query.MaxAmount is { } max)
            deals = deals.Where(d => d.Amount <= max);
        if (query.Currency is { } currency)
            deals = deals.Where(d => d.Currency == currency);
        if (query.CloseFrom is { } closeFrom)
            deals = deals.Where(d => d.ExpectedCloseDate >= closeFrom);
        if (query.CloseTo is { } closeTo)
            deals = deals.Where(d => d.ExpectedCloseDate <= closeTo);
        if (query.OwnerId is { } ownerId)
            deals = deals.Where(d => d.OwnerId == ownerId);                     // Kapsam filtresine EK olarak (daraltır, genişletmez)
        if (query.CompanyId is { } companyId)
            deals = deals.Where(d => d.CompanyId == companyId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = SearchPattern.Contains(query.Search);
            deals = deals.Where(d => EF.Functions.Like(d.Title.ToLower(), pattern, SearchPattern.EscapeChar));
        }

        var (field, descending) = PageQueryRules.ParseSort(query.Sort, "createdAt", defaultDescending: true);
        deals = (field, descending) switch
        {
            ("amount", false) => deals.OrderBy(d => d.Amount).ThenBy(d => d.Id),
            ("amount", true) => deals.OrderByDescending(d => d.Amount).ThenByDescending(d => d.Id),
            ("expectedclosedate", false) => deals.OrderBy(d => d.ExpectedCloseDate).ThenBy(d => d.Id),
            ("expectedclosedate", true) => deals.OrderByDescending(d => d.ExpectedCloseDate).ThenByDescending(d => d.Id),
            ("title", false) => deals.OrderBy(d => d.Title).ThenBy(d => d.Id),
            ("title", true) => deals.OrderByDescending(d => d.Title).ThenByDescending(d => d.Id),
            (_, false) => deals.OrderBy(d => d.CreatedAt).ThenBy(d => d.Id),
            _ => deals.OrderByDescending(d => d.CreatedAt).ThenByDescending(d => d.Id)
        };

        return await deals.Select(DealResponse.Projection).ToPagedResultAsync(query, ct);
    }

    public async Task<Result<IReadOnlyList<DealResponse>>> GetByCompanyAsync(int companyId, CancellationToken ct)
    {
        if (await db.CheckCompanyRouteAsync(companyId, authorizer, ct) is { } error)
            return error;

        var scope = await scopes.GetAsync(ct);
        var deals = await db.Deals
            .AsNoTracking()
            .Where(d => d.CompanyId == companyId)
            .VisibleTo(scope)                               // Firma benim olsa da başkasına atanmış fırsatı görmem
            .OrderByDescending(d => d.CreatedAt)
            .Select(DealResponse.Projection)
            .ToListAsync(ct);
        return deals;
    }

    public async Task<Result<DealResponse>> GetByIdAsync(int id, CancellationToken ct)
    {
        var deal = await db.Deals
            .AsNoTracking()
            .Where(d => d.Id == id)
            .Select(DealResponse.Projection)
            .FirstOrDefaultAsync(ct);

        if (deal is null)
            return Error.NotFound("Fırsat", id);
        if (!await authorizer.CanAccessAsync(deal.OwnerId, ct))
            return Error.Forbidden();
        return deal;
    }

    public async Task<Result<DealResponse>> CreateAsync(CreateDealRequest request, CancellationToken ct)
    {
        if (await db.CheckCompanyReferenceAsync(request.CompanyId, authorizer, ct) is { } companyError)
            return companyError;
        if (await db.CheckContactInCompanyAsync(request.ContactId, request.CompanyId, ct) is { } contactError)
            return contactError;

        var deal = Deal.Open(request.CompanyId, request.ContactId, request.Title.Trim(), request.Amount,
            request.Currency ?? Currencies.Default, request.ExpectedCloseDate, currentUser.Id, clock.GetUtcNow().UtcDateTime);
        db.Deals.Add(deal);
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(deal.Id, ct);
    }

    public async Task<Result> UpdateAsync(int id, UpdateDealRequest request, CancellationToken ct)
    {
        var deal = await db.Deals.FindAsync([id], ct);
        if (deal is null)
            return Error.NotFound("Fırsat", id);
        if (!await authorizer.CanAccessAsync(deal.OwnerId, ct))
            return Error.Forbidden();
        if (await db.CheckContactInCompanyAsync(request.ContactId, deal.CompanyId, ct) is { } error)
            return error;

        // İstemcinin gördüğü sürümü "orijinal değer" yap: EF UPDATE'e "WHERE xmin = @version" ekler.
        // Kayıt bu arada değiştiyse 0 satır etkilenir → DbUpdateConcurrencyException → GlobalExceptionHandler 409.
        db.Entry(deal).Property(d => d.Version).OriginalValue = request.Version!.Value;

        deal.ContactId = request.ContactId;
        deal.Title = request.Title.Trim();
        deal.Amount = request.Amount;
        deal.Currency = request.Currency ?? Currencies.Default;
        deal.ExpectedCloseDate = request.ExpectedCloseDate;
        // Tarih ileri alındı: gece job'ını beklemeden işareti kaldır. "Bugün" OverdueDealsJob ile AYNI takvime göre (TSİ);
        // önceden UTC tarih kullanılıyordu ve gece 00:00–03:00 arası job ile servis farklı gün görüyordu.
        if (deal.IsOverdue && (request.ExpectedCloseDate is null || request.ExpectedCloseDate >= BusinessTime.Today(clock)))
            deal.IsOverdue = false;
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    // PATCH /api/deals/{id}/stage — aşama geçişi. Kurallar Deal.ChangeStage'de (domain); servis sadece
    // yetki, sürüm ve kaydetmeyle ilgilenir. Tarihçe satırı ve (kazanıldıysa) DealWonEvent aynı SaveChanges'te yazılır.
    public async Task<Result<DealResponse>> ChangeStageAsync(int id, ChangeDealStageRequest request, CancellationToken ct)
    {
        var deal = await db.Deals.FindAsync([id], ct);
        if (deal is null)
            return Error.NotFound("Fırsat", id);
        if (!await authorizer.CanAccessAsync(deal.OwnerId, ct))
            return Error.Forbidden();

        db.Entry(deal).Property(d => d.Version).OriginalValue = request.Version!.Value;

        if (deal.ChangeStage(request.Stage!.Value, request.LostReason, currentUser.Id, clock.GetUtcNow().UtcDateTime) is { } domainError)
            return Error.BusinessRule(domainError.Message);

        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(id, ct);      // Yeni sürüm numarasıyla dön (istemci sonraki değişiklikte bunu kullanır)
    }

    public async Task<Result<IReadOnlyList<DealStageHistoryResponse>>> GetHistoryAsync(int id, CancellationToken ct)
    {
        var ownerId = await db.Deals.Where(d => d.Id == id).Select(d => (int?)d.OwnerId).FirstOrDefaultAsync(ct);
        if (ownerId is null)
            return Error.NotFound("Fırsat", id);
        if (!await authorizer.CanAccessAsync(ownerId.Value, ct))
            return Error.Forbidden();

        var history = await db.DealStageHistory.AsNoTracking()
            .Where(h => h.DealId == id)
            .OrderBy(h => h.ChangedAt).ThenBy(h => h.Id)
            .Select(h => new DealStageHistoryResponse(h.FromStage, h.ToStage, h.Note, h.ChangedById, h.ChangedAt))
            .ToListAsync(ct);
        return history;
    }

    // Kanban: 2 + 6 sorgu. (1) Aşama + para birimine göre adet ve toplam: tek GROUP BY. (2) Her aşama için ilk N kart:
    // aşama sayısı sabit (6), N+1 değil. Tek sorguda "her gruptan ilk N" için ROW_NUMBER() window function gerekir
    // (bkz. sql/04-raporlama-sql.sql); okunurluk için burada aşama başına bir sorgu.
    public async Task<DealBoardResponse> GetBoardAsync(DealBoardQuery query, CancellationToken ct)
    {
        var scope = await scopes.GetAsync(ct);
        var closedSince = clock.GetUtcNow().UtcDateTime.AddDays(-query.ClosedWithinDays);
        var deals = db.Deals.AsNoTracking().VisibleTo(scope)
            // Açık fırsatların hepsi; kapananlardan sadece yakın zamanda kapananlar
            .Where(d => (d.Stage != DealStage.Won && d.Stage != DealStage.Lost) || d.ClosedAt >= closedSince);
        if (query.OwnerId is { } ownerId)
            deals = deals.Where(d => d.OwnerId == ownerId);

        var totals = await deals
            .GroupBy(d => new { d.Stage, d.Currency })
            .Select(g => new { g.Key.Stage, g.Key.Currency, Count = g.Count(), Amount = g.Sum(d => d.Amount) })
            .ToListAsync(ct);

        var columns = new List<DealBoardColumn>();
        foreach (var stage in Enum.GetValues<DealStage>())
        {
            var cards = await deals
                .Where(d => d.Stage == stage)
                .OrderBy(d => d.ExpectedCloseDate).ThenByDescending(d => d.Amount).ThenBy(d => d.Id)
                .Take(query.CardLimit)
                .Select(d => new DealCard(d.Id, d.Title, d.Amount, d.Currency, d.Company.Name, d.OwnerId, d.ExpectedCloseDate, d.Version))
                .ToListAsync(ct);
            var stageTotals = totals.Where(t => t.Stage == stage).ToList();
            columns.Add(new DealBoardColumn(
                stage,
                stageTotals.Sum(t => t.Count),
                stageTotals.OrderBy(t => t.Currency).Select(t => new CurrencyTotal(t.Currency, t.Amount)).ToList(),
                cards));
        }
        return new DealBoardResponse(columns);
    }

    public async Task<Result> AssignOwnerAsync(int id, AssignOwnerRequest request, CancellationToken ct)
    {
        var deal = await db.Deals.FindAsync([id], ct);
        if (deal is null)
            return Error.NotFound("Fırsat", id);
        if (!await authorizer.CanAccessAsync(deal.OwnerId, ct))
            return Error.Forbidden();
        if (await ownerAssignment.CheckNewOwnerAsync(request.OwnerId, ct) is { } error)
            return error;

        deal.AssignTo(request.OwnerId, currentUser.Id, clock.GetUtcNow().UtcDateTime);   // DealAssignedEvent → bildirim (Adım 12)
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct)
    {
        var ownerId = await db.Deals.Where(d => d.Id == id).Select(d => (int?)d.OwnerId).FirstOrDefaultAsync(ct);
        if (ownerId is null)
            return Error.NotFound("Fırsat", id);
        if (!await authorizer.CanAccessAsync(ownerId.Value, ct))
            return Error.Forbidden();
        // Soft delete: Remove → interceptor UPDATE'e çevirir (is_deleted = true) ve audit log yazar
        var entity = await db.Deals.FirstAsync(x => x.Id == id, ct);
        db.Deals.Remove(entity);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }
}
