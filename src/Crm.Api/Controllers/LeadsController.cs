using Crm.Api.Common.Results;
using Crm.Application.Common.Paging;
using Crm.Application.Leads;
using Microsoft.AspNetCore.Mvc;

namespace Crm.Api.Controllers;

// Potansiyel müşteriler. Görünürlük sahibine göre (firma/fırsat gibi).
[ApiController]
[Route("api/leads")]
public class LeadsController(ILeadService leads) : ControllerBase
{
    [HttpGet]
    public async Task<PagedResult<LeadResponse>> GetPage([FromQuery] LeadListQuery query, CancellationToken ct)
        => await leads.GetPageAsync(query, ct);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<LeadResponse>> GetById(int id, CancellationToken ct)
        => (await leads.GetByIdAsync(id, ct)).ToActionResult(this);

    [HttpPost]
    public async Task<ActionResult<LeadResponse>> Create(CreateLeadRequest request, CancellationToken ct)
    {
        var created = await leads.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateLeadRequest request, CancellationToken ct)
        => (await leads.UpdateAsync(id, request, ct)).ToActionResult(this);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => (await leads.DeleteAsync(id, ct)).ToActionResult(this);

    // POST /api/leads/5/convert — firma + kişi + (opsiyonel) fırsat, tek transaction
    [HttpPost("{id:int}/convert")]
    public async Task<ActionResult<ConvertLeadResponse>> Convert(int id, ConvertLeadRequest request, CancellationToken ct)
        => (await leads.ConvertAsync(id, request, ct)).ToActionResult(this);
}
