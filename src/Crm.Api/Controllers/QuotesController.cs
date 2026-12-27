using Crm.Api.Common.Results;
using Crm.Application.Common.Paging;
using Crm.Application.Quotes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Crm.Api.Controllers;

// Teklifler (Adım 13). Durum akışı: Draft → (send) Sent → (accept) Accepted | (reject) Rejected.
// Kabul → fırsat otomatik "Kazanıldı" (outbox üzerinden, birkaç saniye içinde).
[ApiController]
[Route("api/quotes")]
[Authorize]
public class QuotesController(IQuoteService quotes) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<QuoteListItemResponse>>> GetPage([FromQuery] QuoteListQuery query, CancellationToken ct) =>
        Ok(await quotes.GetPageAsync(query, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<QuoteResponse>> Get(int id, CancellationToken ct) =>
        (await quotes.GetByIdAsync(id, ct)).ToActionResult(this);

    [HttpPost]
    public async Task<ActionResult<QuoteResponse>> Create(CreateQuoteRequest request, CancellationToken ct)
    {
        var result = await quotes.CreateAsync(request, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value.Id }, result.Value)
            : result.ToActionResult(this);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<QuoteResponse>> Update(int id, UpdateQuoteRequest request, CancellationToken ct) =>
        (await quotes.UpdateAsync(id, request, ct)).ToActionResult(this);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        (await quotes.DeleteAsync(id, ct)).ToActionResult(this);

    // PDF'i indir. Tarayıcıda açılsın diye "inline"; ?download=true ile indirme penceresi.
    [HttpGet("{id:int}/pdf")]
    public async Task<IActionResult> Pdf(int id, [FromQuery] bool download, CancellationToken ct)
    {
        var result = await quotes.GetPdfAsync(id, ct);
        if (!result.IsSuccess)
            return result.ToActionResult(this).Result!;
        var (fileName, content) = result.Value;
        if (download)
            return File(content, "application/pdf", fileName);
        Response.Headers.ContentDisposition = $"inline; filename=\"{fileName}\"";
        return File(content, "application/pdf");
    }

    [HttpPost("{id:int}/send")]
    public async Task<ActionResult<QuoteResponse>> Send(int id, SendQuoteRequest request, CancellationToken ct) =>
        (await quotes.SendAsync(id, request, ct)).ToActionResult(this);

    [HttpPost("{id:int}/accept")]
    public async Task<ActionResult<QuoteResponse>> Accept(int id, CancellationToken ct) =>
        (await quotes.AcceptAsync(id, ct)).ToActionResult(this);

    [HttpPost("{id:int}/reject")]
    public async Task<ActionResult<QuoteResponse>> Reject(int id, RejectQuoteRequest request, CancellationToken ct) =>
        (await quotes.RejectAsync(id, request, ct)).ToActionResult(this);
}
