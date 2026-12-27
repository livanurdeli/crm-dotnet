using Crm.Application.Common.Paging;
using Crm.Api.Common.Results;
using Crm.Application.Activities;
using Microsoft.AspNetCore.Mvc;

namespace Crm.Api.Controllers;

// Aktiviteler firmasının sahibine göre görünür. Yapı CompaniesController ile aynı.
[ApiController]
[Route("api/activities")]
public class ActivitiesController(IActivityService activities) : ControllerBase
{
    // GET /api/activities?type=&isCompleted=&dueFrom=&dueTo=&companyId=&dealId=&sort=dueAt&page=1
    [HttpGet]
    public async Task<PagedResult<ActivityResponse>> GetPage([FromQuery] ActivityListQuery query, CancellationToken ct)
        => await activities.GetPageAsync(query, ct);

    // GET /api/companies/5/activities — alt kaynak (firma yoksa 404, senin değilse 403)
    [HttpGet("/api/companies/{companyId:int}/activities")]
    public async Task<ActionResult<IReadOnlyList<ActivityResponse>>> GetByCompany(int companyId, CancellationToken ct)
        => (await activities.GetByCompanyAsync(companyId, ct)).ToActionResult(this);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ActivityResponse>> GetById(int id, CancellationToken ct)
        => (await activities.GetByIdAsync(id, ct)).ToActionResult(this);

    [HttpPost]
    public async Task<ActionResult<ActivityResponse>> Create(CreateActivityRequest request, CancellationToken ct)
        => (await activities.CreateAsync(request, ct))
            .ToActionResult(this, x => CreatedAtAction(nameof(GetById), new { id = x.Id }, x));

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateActivityRequest request, CancellationToken ct)
        => (await activities.UpdateAsync(id, request, ct)).ToActionResult(this);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => (await activities.DeleteAsync(id, ct)).ToActionResult(this);
}
