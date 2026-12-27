using Crm.Application.Common;
using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Paging;
using Crm.Application.Common.Results;
using Crm.Application.Common.Security;
using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Leads;

// Lead'in kendi sahibi var (oluşturan temsilci); görünürlük firma ve fırsattaki gibi AccessScope'a göre.
public class LeadService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IAccessScopeProvider scopes,
    IResourceAuthorizer authorizer,
    TimeProvider clock) : ILeadService
{
    public async Task<PagedResult<LeadResponse>> GetPageAsync(LeadListQuery query, CancellationToken ct)
    {
        var scope = await scopes.GetAsync(ct);
        var leads = db.Leads.AsNoTracking().VisibleTo(scope);
        if (query.Status is { } status)
            leads = leads.Where(l => l.Status == status);
        if (query.OwnerId is { } ownerId)
            leads = leads.Where(l => l.OwnerId == ownerId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = SearchPattern.Contains(query.Search);
            leads = leads.Where(l =>
                EF.Functions.Like((l.FirstName + " " + l.LastName).ToLower(), pattern, SearchPattern.EscapeChar)
                || EF.Functions.Like(l.CompanyName.ToLower(), pattern, SearchPattern.EscapeChar)
                || EF.Functions.Like(l.Email!.ToLower(), pattern, SearchPattern.EscapeChar));
        }

        var (field, descending) = PageQueryRules.ParseSort(query.Sort, "createdAt", defaultDescending: true);
        leads = (field, descending) switch
        {
            ("companyname", false) => leads.OrderBy(l => l.CompanyName).ThenBy(l => l.Id),
            ("companyname", true) => leads.OrderByDescending(l => l.CompanyName).ThenByDescending(l => l.Id),
            ("lastname", false) => leads.OrderBy(l => l.LastName).ThenBy(l => l.FirstName).ThenBy(l => l.Id),
            ("lastname", true) => leads.OrderByDescending(l => l.LastName).ThenByDescending(l => l.FirstName).ThenByDescending(l => l.Id),
            (_, false) => leads.OrderBy(l => l.CreatedAt).ThenBy(l => l.Id),
            _ => leads.OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id)
        };
        return await leads.Select(LeadResponse.Projection).ToPagedResultAsync(query, ct);
    }

    public async Task<Result<LeadResponse>> GetByIdAsync(int id, CancellationToken ct)
    {
        var lead = await db.Leads.AsNoTracking().Where(l => l.Id == id).Select(LeadResponse.Projection).FirstOrDefaultAsync(ct);
        if (lead is null)
            return Error.NotFound("Lead", id);
        return await authorizer.CanAccessAsync(lead.OwnerId, ct) ? lead : Error.Forbidden();
    }

    public async Task<LeadResponse> CreateAsync(CreateLeadRequest request, CancellationToken ct)
    {
        var lead = new Lead
        {
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = request.Email.NullIfWhiteSpace(),
            Phone = request.Phone.NullIfWhiteSpace(),
            CompanyName = request.CompanyName.Trim(),
            Title = request.Title.NullIfWhiteSpace(),
            Source = request.Source.NullIfWhiteSpace(),
            Notes = request.Notes.NullIfWhiteSpace(),
            OwnerId = currentUser.Id
            // CreatedAt/CreatedBy: AuditInterceptor doldurur (diğer servislerle aynı)
        };
        db.Leads.Add(lead);
        await db.SaveChangesAsync(ct);
        return (await GetByIdAsync(lead.Id, ct)).Value;
    }

    public async Task<Result> UpdateAsync(int id, UpdateLeadRequest request, CancellationToken ct)
    {
        var lead = await db.Leads.FindAsync([id], ct);
        if (lead is null)
            return Error.NotFound("Lead", id);
        if (!await authorizer.CanAccessAsync(lead.OwnerId, ct))
            return Error.Forbidden();
        if (lead.Status != request.Status && lead.ChangeStatus(request.Status!.Value) is { } statusError)
            return Error.BusinessRule(statusError.Message);
        if (lead.IsConverted)
            return Error.BusinessRule("Dönüştürülmüş lead değiştirilemez.");

        lead.FirstName = request.FirstName.Trim();
        lead.LastName = request.LastName.Trim();
        lead.Email = request.Email.NullIfWhiteSpace();
        lead.Phone = request.Phone.NullIfWhiteSpace();
        lead.CompanyName = request.CompanyName.Trim();
        lead.Title = request.Title.NullIfWhiteSpace();
        lead.Source = request.Source.NullIfWhiteSpace();
        lead.Notes = request.Notes.NullIfWhiteSpace();
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct)
    {
        var lead = await db.Leads.FindAsync([id], ct);
        if (lead is null)
            return Error.NotFound("Lead", id);
        if (!await authorizer.CanAccessAsync(lead.OwnerId, ct))
            return Error.Forbidden();
        db.Leads.Remove(lead);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    // LEAD → MÜŞTERİ DÖNÜŞÜMÜ: firma + kişi + (isteğe bağlı) fırsat + lead'in durumu TEK İŞLEM.
    // Birden çok SaveChanges var (her biri önceki adımın ürettiği id'ye ihtiyaç duyuyor), bu yüzden açık transaction:
    // aradaki herhangi bir adım hata verirse (exception) "await using" transaction'ı Commit edilmeden kapatır →
    // PostgreSQL ROLLBACK yapar, yarım müşteri kaydı kalmaz. (Tek SaveChanges zaten kendi transaction'ındadır;
    // birden fazlasını bir arada tutmak için BeginTransaction gerekir.)
    public async Task<Result<ConvertLeadResponse>> ConvertAsync(int id, ConvertLeadRequest request, CancellationToken ct)
    {
        var lead = await db.Leads.FindAsync([id], ct);
        if (lead is null)
            return Error.NotFound("Lead", id);
        if (!await authorizer.CanAccessAsync(lead.OwnerId, ct))
            return Error.Forbidden();
        if (lead.CanConvert() is { } convertError)
            return Error.BusinessRule(convertError.Message);

        // Kontroller transaction'dan ÖNCE: beklenen hatalarda (422/409) transaction açmaya gerek yok
        if (request.ExistingCompanyId is { } existingId
            && await db.CheckCompanyReferenceAsync(existingId, authorizer, ct) is { } companyError)
            return companyError;
        var taxNumber = request.TaxNumber.NullIfWhiteSpace();
        if (request.ExistingCompanyId is null && taxNumber is not null
            && await db.Companies.AnyAsync(c => c.TaxNumber == taxNumber, ct))
            return Error.Conflict($"{taxNumber} vergi numaralı bir firma zaten var; existingCompanyId ile o firmaya bağlayın.");

        var now = clock.GetUtcNow().UtcDateTime;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // 1) Firma (yeni veya mevcut)
        int companyId;
        if (request.ExistingCompanyId is { } existing)
        {
            companyId = existing;
        }
        else
        {
            var company = new Company
            {
                Name = lead.CompanyName,
                Industry = request.Industry.NullIfWhiteSpace(),
                TaxNumber = taxNumber,
                Phone = lead.Phone,
                OwnerId = lead.OwnerId,         // Müşteri, lead'in sahibine geçer
                CreatedAt = now
            };
            db.Companies.Add(company);
            await db.SaveChangesAsync(ct);      // INSERT companies → company.Id artık belli
            companyId = company.Id;
        }

        // 2) Kişi
        var contact = new Contact
        {
            CompanyId = companyId,
            FirstName = lead.FirstName,
            LastName = lead.LastName,
            Title = lead.Title,
            Email = lead.Email,
            Phone = lead.Phone,
            CreatedAt = now
        };
        db.Contacts.Add(contact);
        await db.SaveChangesAsync(ct);

        // 3) Fırsat (opsiyonel)
        int? dealId = null;
        if (request.Deal is { } d)
        {
            var deal = Deal.Open(companyId, contact.Id, d.Title.Trim(), d.Amount, d.Currency ?? Currencies.Default,
                                 d.ExpectedCloseDate, lead.OwnerId, now);
            db.Deals.Add(deal);
            await db.SaveChangesAsync(ct);
            dealId = deal.Id;
        }

        // 4) Lead'i işaretle
        lead.MarkConverted(companyId, contact.Id, dealId, now);
        await db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);      // Buraya kadar hata yoksa hepsi kalıcı olur
        return new ConvertLeadResponse(lead.Id, companyId, contact.Id, dealId);
    }
}
