using Crm.Api.Common.Results;
using Crm.Application.Common.Paging;
using Crm.Application.Quotes;
using Microsoft.AspNetCore.Mvc;

namespace Crm.Api.Controllers;

// Teklifler (Adım 13). Durum akışı: Draft → (send) Sent → (accept) Accepted | (reject) Rejected.
// Kabul → fırsat otomatik "Kazanıldı" (outbox üzerinden, birkaç saniye içinde).
[ApiController]
[Route("api/quotes")]
public class QuotesController(IQuoteService quotes) : ControllerBase
{
    [HttpGet]
    public async Task<PagedResult<QuoteListItemResponse>> GetPage([FromQuery] QuoteListQuery query, CancellationToken ct) =>
        await quotes.GetPageAsync(query, ct);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<QuoteResponse>> Get(int id, CancellationToken ct) =>
        (await quotes.GetByIdAsync(id, ct)).ToActionResult(this);

    [HttpPost]
    public async Task<ActionResult<QuoteResponse>> Create(CreateQuoteRequest request, CancellationToken ct) =>
        (await quotes.CreateAsync(request, ct))
            .ToActionResult(this, q => CreatedAtAction(nameof(Get), new { id = q.Id }, q));

    [HttpPut("{id:int}")]
    public async Task<ActionResult<QuoteResponse>> Update(int id, UpdateQuoteRequest request, CancellationToken ct) =>
        (await quotes.UpdateAsync(id, request, ct)).ToActionResult(this);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        (await quotes.DeleteAsync(id, ct)).ToActionResult(this);

    // PDF'i indir. Tarayıcıda açılsın diye "inline"; ?download=true ile indirme penceresi.
    [HttpGet("{id:int}/pdf")]
    public async Task<IActionResult> Pdf(int id, [FromQuery] bool download, CancellationToken ct)
        => (await quotes.GetPdfAsync(id, ct)).ToResponse(this, pdf =>
        {
            if (download)
                return File(pdf.Content, ContentTypes.Pdf, pdf.FileName);
            Response.Headers.ContentDisposition = $"inline; filename=\"{pdf.FileName}\"";
            return File(pdf.Content, ContentTypes.Pdf);
        });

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
