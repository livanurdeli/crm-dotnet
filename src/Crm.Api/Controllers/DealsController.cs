using Crm.Application.Common.Paging;
using Crm.Api.Common.Results;
using Crm.Api.Common.Security;
using Crm.Application.Common.Ownership;
using Crm.Application.Deals;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Crm.Api.Controllers;

[ApiController]
[Route("api/deals")]
public class DealsController(IDealService deals) : ControllerBase
{
    // GET /api/deals?stage=Proposal&minAmount=&maxAmount=&currency=&closeFrom=&closeTo=&ownerId=&search=&sort=-amount&page=1
    [HttpGet]
    public async Task<PagedResult<DealResponse>> GetPage([FromQuery] DealListQuery query, CancellationToken ct)
        => await deals.GetPageAsync(query, ct);

    // GET /api/companies/5/deals — alt kaynak. Başında "/" olan route, controller'ın [Route] önekini yok sayar.
    [HttpGet("/api/companies/{companyId:int}/deals")]
    public async Task<ActionResult<IReadOnlyList<DealResponse>>> GetByCompany(int companyId, CancellationToken ct)
        => (await deals.GetByCompanyAsync(companyId, ct)).ToActionResult(this);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<DealResponse>> GetById(int id, CancellationToken ct)
        => (await deals.GetByIdAsync(id, ct)).ToActionResult(this);

    [HttpPost]
    public async Task<ActionResult<DealResponse>> Create(CreateDealRequest request, CancellationToken ct)
        => (await deals.CreateAsync(request, ct))
            .ToActionResult(this, d => CreatedAtAction(nameof(GetById), new { id = d.Id }, d));

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateDealRequest request, CancellationToken ct)
        => (await deals.UpdateAsync(id, request, ct)).ToActionResult(this);

    // PATCH /api/deals/5/stage  { "stage": "Lost", "lostReason": "...", "version": 123 } — kurallı aşama geçişi
    [HttpPatch("{id:int}/stage")]
    public async Task<ActionResult<DealResponse>> ChangeStage(int id, ChangeDealStageRequest request, CancellationToken ct)
        => (await deals.ChangeStageAsync(id, request, ct)).ToActionResult(this);

    // GET /api/deals/5/history — aşama geçmişi
    [HttpGet("{id:int}/history")]
    public async Task<ActionResult<IReadOnlyList<DealStageHistoryResponse>>> GetHistory(int id, CancellationToken ct)
        => (await deals.GetHistoryAsync(id, ct)).ToActionResult(this);

    // GET /api/deals/board — Kanban: aşamalara göre gruplanmış fırsatlar ve toplamlar
    [HttpGet("board")]
    public async Task<DealBoardResponse> GetBoard([FromQuery] DealBoardQuery query, CancellationToken ct)
        => await deals.GetBoardAsync(query, ct);

    // PUT /api/deals/5/owner — fırsatı başka temsilciye ata (müdür: sadece ekibine, admin: herkese)
    [HttpPut("{id:int}/owner")]
    [Authorize(Policy = Policies.CanAssignOwner)]
    public async Task<IActionResult> AssignOwner(int id, AssignOwnerRequest request, CancellationToken ct)
        => (await deals.AssignOwnerAsync(id, request, ct)).ToActionResult(this);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => (await deals.DeleteAsync(id, ct)).ToActionResult(this);
}
