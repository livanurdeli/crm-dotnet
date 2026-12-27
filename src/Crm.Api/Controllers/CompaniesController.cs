using Crm.Application.Common.Paging;
using Crm.Api.Common.Results;
using Crm.Api.Common.Security;
using Crm.Application.Common.Ownership;
using Crm.Application.Companies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Crm.Api.Controllers;

// Controller'ın TEK işi HTTP: isteği al, Application'a ilet, Result'ı durum koduna çevir. İş mantığı burada yok.
// - Giriş zorunlu: fallback policy (bkz. SecurityExtensions). Token yoksa 401.
// - Doğrulama: FluentValidationFilter action'dan önce çalışır (400).
// - Kim neyi görür: serviste (liste filtrelenir, başkasının kaydı 403).
[ApiController]
[Route("api/companies")]
public class CompaniesController(ICompanyService companies) : ControllerBase
{
    // GET /api/companies?search=&industry=&ownerId=&createdFrom=&createdTo=&sort=-createdAt&page=1&pageSize=20
    // Görebildiğin firmalar, kişi ve açık fırsat sayılarıyla; sayfalı (PagedResult)
    [HttpGet]
    public async Task<PagedResult<CompanyListItemResponse>> GetPage([FromQuery] CompanyListQuery query, CancellationToken ct)
        => await companies.GetPageAsync(query, ct);

    // GET /api/companies/feed?cursor=...&pageSize=50 — keyset (cursor) pagination: en yeniler önce, sonsuz kaydırma için
    [HttpGet("feed")]
    public async Task<CursorPage<CompanyListItemResponse>> GetFeed([FromQuery] CompanyFeedQuery query, CancellationToken ct)
        => await companies.GetFeedAsync(query, ct);

    // GET /api/companies/export?search=&industry=...&sort= — listedeki filtrelerle Excel (.xlsx). En fazla 50.000 satır.
    // [FromServices]: sadece bu action'ın kullandığı servis; constructor'ı şişirmez.
    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] CompanyListQuery query, [FromServices] ICompanyExportService export, CancellationToken ct)
    {
        var result = await export.ExportAsync(query, ct);
        if (!result.IsSuccess)
            return result.ToActionResult(this).Result!;
        return File(result.Value.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.Value.FileName);
    }

    // POST /api/companies/bulk/assign-owner {companyIds:[...], ownerId} — ExecuteUpdate ile tek UPDATE (müdür/admin)
    [HttpPost("bulk/assign-owner")]
    [Authorize(Policy = Policies.CanAssignOwner)]
    public async Task<ActionResult<BulkAssignOwnerResponse>> BulkAssignOwner(
        BulkAssignOwnerRequest request, [FromServices] ICompanyBulkService bulk, CancellationToken ct)
        => (await bulk.AssignOwnerAsync(request, ct)).ToActionResult(this);

    // GET /api/companies/5 — kişileri ve açık fırsatlarıyla
    [HttpGet("{id:int}")]
    public async Task<ActionResult<CompanyDetailResponse>> GetById(int id, CancellationToken ct)
        => (await companies.GetByIdAsync(id, ct)).ToActionResult(this);

    // POST /api/companies — oluşturan kişi sahibi olur
    [HttpPost]
    public async Task<ActionResult<CompanyResponse>> Create(CreateCompanyRequest request, CancellationToken ct)
        => (await companies.CreateAsync(request, ct))
            .ToActionResult(this, c => CreatedAtAction(nameof(GetById), new { id = c.Id }, c));   // 201 + Location

    // PUT /api/companies/5
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateCompanyRequest request, CancellationToken ct)
        => (await companies.UpdateAsync(id, request, ct)).ToActionResult(this);                  // 204

    // PUT /api/companies/5/owner — sahibini değiştir (sadece müdür ve admin; temsilci 403)
    [HttpPut("{id:int}/owner")]
    [Authorize(Policy = Policies.CanAssignOwner)]
    public async Task<IActionResult> AssignOwner(int id, AssignOwnerRequest request, CancellationToken ct)
        => (await companies.AssignOwnerAsync(id, request, ct)).ToActionResult(this);

    // GET /api/companies/5/history — değişiklik geçmişi (audit log): kim, ne zaman, hangi alan neyden neye
    [HttpGet("{id:int}/history")]
    public async Task<ActionResult<IReadOnlyList<Crm.Application.Auditing.AuditEntryResponse>>> GetHistory(int id, CancellationToken ct)
        => (await companies.GetHistoryAsync(id, ct)).ToActionResult(this);

    // DELETE /api/companies/5 — fırsatı varsa 409. Soft delete: çöp kutusundan geri getirilebilir
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => (await companies.DeleteAsync(id, ct)).ToActionResult(this);
}
