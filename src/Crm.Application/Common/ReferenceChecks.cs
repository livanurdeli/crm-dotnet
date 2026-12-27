using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Results;
using Crm.Application.Common.Security;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Common;

// Servislerde tekrar eden "bu id var mı, bu kullanıcı ona erişebilir mi?" kontrolleri.
// Hepsi sorun yoksa null, varsa bir Error döner. Kullanımı:
//   if (await db.CheckCompanyReferenceAsync(id, authorizer, ct) is { } error) return error;
public static class ReferenceChecks
{
    // URL'deki firma (GET /api/companies/5/contacts): yoksa 404, erişim yoksa 403.
    public static async Task<Error?> CheckCompanyRouteAsync(
        this IAppDbContext db, int companyId, IResourceAuthorizer authorizer, CancellationToken ct)
    {
        var ownerId = await GetCompanyOwnerAsync(db, companyId, ct);
        if (ownerId is null)
            return Error.NotFound("Firma", companyId);
        return await authorizer.CanAccessAsync(ownerId.Value, ct) ? null : Error.Forbidden();
    }

    // Gövdedeki firma ({"companyId": 5}): yoksa 422 (URL'deki kaynak var, sorun gönderilen veride), erişim yoksa 403.
    public static async Task<Error?> CheckCompanyReferenceAsync(
        this IAppDbContext db, int companyId, IResourceAuthorizer authorizer, CancellationToken ct)
    {
        var ownerId = await GetCompanyOwnerAsync(db, companyId, ct);
        if (ownerId is null)
            return Error.BusinessRule($"Firma bulunamadı (id: {companyId}).");
        return await authorizer.CanAccessAsync(ownerId.Value, ct)
            ? null
            : Error.Forbidden($"Firma (id: {companyId}) üzerinde yetkiniz yok.");
    }

    // Kişi verildiyse AYNI firmanın kişisi olmalı (A firmasının fırsatına B firmasının kişisi bağlanamaz).
    public static async Task<Error?> CheckContactInCompanyAsync(
        this IAppDbContext db, int? contactId, int companyId, CancellationToken ct)
    {
        if (contactId is null || await db.Contacts.AnyAsync(c => c.Id == contactId && c.CompanyId == companyId, ct))
            return null;
        return Error.BusinessRule($"Kişi (id: {contactId}) bulunamadı veya bu firmaya (id: {companyId}) ait değil.");
    }

    public static async Task<Error?> CheckDealInCompanyAsync(
        this IAppDbContext db, int? dealId, int companyId, CancellationToken ct)
    {
        if (dealId is null || await db.Deals.AnyAsync(d => d.Id == dealId && d.CompanyId == companyId, ct))
            return null;
        return Error.BusinessRule($"Fırsat (id: {dealId}) bulunamadı veya bu firmaya (id: {companyId}) ait değil.");
    }

    // (int?) cast: kayıt yoksa FirstOrDefault 0 yerine null dönsün → "yok" ile "sahibi 0" karışmasın
    private static Task<int?> GetCompanyOwnerAsync(IAppDbContext db, int companyId, CancellationToken ct) =>
        db.Companies.Where(c => c.Id == companyId).Select(c => (int?)c.OwnerId).FirstOrDefaultAsync(ct);
}
