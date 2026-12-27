using Crm.Application.Common.Paging;
using Crm.Api.Common.Results;
using Crm.Application.Contacts;
using Microsoft.AspNetCore.Mvc;

namespace Crm.Api.Controllers;

// Kişiler firmasının sahibine göre görünür. Yapı CompaniesController ile aynı.
[ApiController]
[Route("api/contacts")]
public class ContactsController(IContactService contacts) : ControllerBase
{
    // GET /api/contacts?search=&companyId=&sort=lastName&page=1
    [HttpGet]
    public async Task<PagedResult<ContactResponse>> GetPage([FromQuery] ContactListQuery query, CancellationToken ct)
        => await contacts.GetPageAsync(query, ct);

    // GET /api/companies/5/contacts — alt kaynak (firma yoksa 404, senin değilse 403)
    [HttpGet("/api/companies/{companyId:int}/contacts")]
    public async Task<ActionResult<IReadOnlyList<ContactResponse>>> GetByCompany(int companyId, CancellationToken ct)
        => (await contacts.GetByCompanyAsync(companyId, ct)).ToActionResult(this);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ContactResponse>> GetById(int id, CancellationToken ct)
        => (await contacts.GetByIdAsync(id, ct)).ToActionResult(this);

    [HttpPost]
    public async Task<ActionResult<ContactResponse>> Create(CreateContactRequest request, CancellationToken ct)
        => (await contacts.CreateAsync(request, ct))
            .ToActionResult(this, x => CreatedAtAction(nameof(GetById), new { id = x.Id }, x));

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateContactRequest request, CancellationToken ct)
        => (await contacts.UpdateAsync(id, request, ct)).ToActionResult(this);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => (await contacts.DeleteAsync(id, ct)).ToActionResult(this);
}
