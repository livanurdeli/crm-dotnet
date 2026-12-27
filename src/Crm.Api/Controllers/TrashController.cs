using Crm.Api.Common.Results;
using Crm.Api.Common.Security;
using Crm.Application.Common.Paging;
using Crm.Application.Trash;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Crm.Api.Controllers;

// Çöp kutusu: soft delete ile silinmiş kayıtlar. Sadece Admin.
[ApiController]
[Route("api/trash")]
[Authorize(Policy = Policies.AdminOnly)]
public class TrashController(ITrashService trash) : ControllerBase
{
    // GET /api/trash?type=companies|contacts|deals|activities|leads&page=1
    [HttpGet]
    public async Task<PagedResult<TrashItemResponse>> GetPage([FromQuery] TrashQuery query, CancellationToken ct)
        => await trash.GetPageAsync(query, ct);

    // POST /api/trash/companies/5/restore — firmayı (ve onunla birlikte silinen kişi/aktiviteleri) geri getir
    [HttpPost("{type}/{id:int}/restore")]
    public async Task<IActionResult> Restore(string type, int id, CancellationToken ct)
        => (await trash.RestoreAsync(type, id, ct)).ToActionResult(this);
}
