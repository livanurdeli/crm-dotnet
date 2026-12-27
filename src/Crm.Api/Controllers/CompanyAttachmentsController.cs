using Crm.Api.Common.Results;
using Crm.Application.Attachments;
using Microsoft.AspNetCore.Mvc;

namespace Crm.Api.Controllers;

// Firma ekleri (Adım 14): sözleşme, imzalı teklif vb. Yetki firmanın yetkisidir (sahibi/müdürü/admin).
[ApiController]
[Route("api/companies/{companyId:int}/attachments")]
public class CompanyAttachmentsController(IAttachmentService attachments) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AttachmentResponse>>> List(int companyId, CancellationToken ct) =>
        (await attachments.ListAsync(companyId, ct)).ToActionResult(this);

    [HttpPost]
    [RequestSizeLimit(AttachmentService.MaxBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = AttachmentService.MaxBytes)]
    public async Task<ActionResult<AttachmentResponse>> Upload(int companyId, IFormFile? file, CancellationToken ct)
    {
        if (file is null)
            return Problem(statusCode: 400, title: "Dosya gerekli", detail: "multipart/form-data içinde 'file' alanı gönderin.");
        await using var stream = file.OpenReadStream();
        return (await attachments.UploadAsync(companyId, stream, file.FileName, file.Length, ct))
            .ToActionResult(this, a => CreatedAtAction(nameof(Download), new { companyId, id = a.Id }, a));
    }

    // Her zaman "attachment" (indir): PDF/resim bile tarayıcıda bizim origin'imizde açılmasın.
    // nosniff: tarayıcı içeriği "tahmin edip" HTML gibi çalıştırmasın.
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Download(int companyId, int id, CancellationToken ct)
    {
        var result = await attachments.DownloadAsync(companyId, id, ct);
        if (!result.IsSuccess)
            return result.ToActionResult(this).Result!;
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);   // Stream'i ASP.NET kapatır
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int companyId, int id, CancellationToken ct) =>
        (await attachments.DeleteAsync(companyId, id, ct)).ToActionResult(this);
}
