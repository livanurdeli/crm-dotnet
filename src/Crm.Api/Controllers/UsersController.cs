using Crm.Api.Common.Results;
using Crm.Api.Common.Security;
using Crm.Application.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Crm.Api.Controllers;

// Kullanıcılar. Listeyi herkes görür ama kapsamına göre (admin: herkes, müdür: ekibi, temsilci: kendisi).
// Rol ve müdür atama sadece Admin.
[ApiController]
[Route("api/users")]
public class UsersController(IUserService users) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<UserResponse>> GetAll(CancellationToken ct)
        => await users.GetAllAsync(ct);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<UserResponse>> GetById(int id, CancellationToken ct)
        => (await users.GetByIdAsync(id, ct)).ToActionResult(this);

    // PUT /api/users/5/role  {"role": "SalesManager"}
    [HttpPut("{id:int}/role")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> ChangeRole(int id, ChangeRoleRequest request, CancellationToken ct)
        => (await users.ChangeRoleAsync(id, request, ct)).ToActionResult(this);

    // PUT /api/users/5/manager  {"managerId": 2}  (null → müdürden ayır)
    [HttpPut("{id:int}/manager")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> SetManager(int id, SetManagerRequest request, CancellationToken ct)
        => (await users.SetManagerAsync(id, request, ct)).ToActionResult(this);
}
