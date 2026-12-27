using Crm.Api.Common.Results;
using Crm.Application.Imports;
using Microsoft.AspNetCore.Mvc;

namespace Crm.Api.Controllers;

// Excel içe aktarma (Adım 14). Akış:
//   1) GET  /api/imports/companies/template  → boş şablon
//   2) POST /api/imports/companies (multipart "file", ?dryRun=true ile sadece doğrulama) → 202 Accepted + iş kaydı
//   3) GET  /api/imports/{id} ile durum (veya SignalR "ImportCompleted" bildirimi)
//   4) GET  /api/imports/{id}/errors → hatalı satırlar Excel olarak
[ApiController]
[Route("api/imports")]
public class ImportsController(IImportService imports) : ControllerBase
{
    private const string Xlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpGet("companies/template")]
    public IActionResult Template() => File(imports.GetCompanyTemplate(), Xlsx, "firma-ice-aktarma-sablonu.xlsx");

    // RequestSizeLimit: gövde bu sınırı aşarsa Kestrel okumayı keser (dosya diske/belleğe hiç alınmaz) → 413.
    // RequestFormLimits: multipart içindeki dosya bölümünün sınırı (varsayılanı 128 MB).
    [HttpPost("companies")]
    [RequestSizeLimit(ImportService.MaxFileBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImportService.MaxFileBytes)]
    public async Task<ActionResult<ImportJobResponse>> StartCompanies(IFormFile? file, [FromQuery] bool dryRun, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return Problem(statusCode: 400, title: "Dosya gerekli", detail: "multipart/form-data içinde 'file' alanıyla bir .xlsx gönderin.");
        await using var stream = file.OpenReadStream();
        var result = await imports.StartCompanyImportAsync(stream, file.FileName, dryRun, ct);
        // 202 Accepted: "aldım, işleyeceğim" (201 değil: henüz bir şey oluşturulmadı). Location: durumu sorgulama adresi.
        return result.ToActionResult(this, job => AcceptedAtAction(nameof(Get), new { id = job.Id }, job));
    }

    [HttpGet]
    public async Task<IReadOnlyList<ImportJobResponse>> Mine(CancellationToken ct) => await imports.GetMineAsync(ct);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ImportJobResponse>> Get(int id, CancellationToken ct) =>
        (await imports.GetAsync(id, ct)).ToActionResult(this);

    [HttpGet("{id:int}/errors")]
    public async Task<IActionResult> Errors(int id, CancellationToken ct)
    {
        var result = await imports.GetErrorReportAsync(id, ct);
        return result.IsSuccess
            ? File(result.Value, Xlsx, $"ice-aktarma-{id}-hatalar.xlsx")
            : result.ToActionResult(this).Result!;
    }
}
