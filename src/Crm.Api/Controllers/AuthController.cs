using Crm.Api.Common.Results;
using Crm.Application.Auth;
using Crm.Application.Common.Security;
using Crm.Application.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Crm.Api.Common.Performance;

namespace Crm.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(IAuthService auth, IUserService users, ICurrentUser currentUser) : ControllerBase
{
    // POST /api/auth/register — yeni kullanıcı (SalesRep olarak) + token çifti
    [HttpPost("register")]
    [EnableRateLimiting(PerformanceExtensions.AuthRateLimit)]     // IP başına dakikada 10 (Adım 11)
    [AllowAnonymous]                                // Fallback policy'den muaf: token'ı olmayan da çağırabilir
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken ct)
        => (await auth.RegisterAsync(request, ct)).ToActionResult(this);

    // POST /api/auth/login — e-posta + şifre → access token (15 dk) + refresh token (7 gün)
    [HttpPost("login")]
    [EnableRateLimiting(PerformanceExtensions.AuthRateLimit)]     // IP başına dakikada 10 (Adım 11)
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
        => (await auth.LoginAsync(request, ct)).ToActionResult(this);

    // POST /api/auth/refresh — refresh token → YENİ çift (eski refresh token iptal edilir)
    [HttpPost("refresh")]
    [EnableRateLimiting(PerformanceExtensions.AuthRateLimit)]     // IP başına dakikada 10 (Adım 11)
    [AllowAnonymous]                                // Access token'ın süresi dolmuş olabilir; refresh token yeterli
    public async Task<ActionResult<AuthResponse>> Refresh(RefreshRequest request, CancellationToken ct)
        => (await auth.RefreshAsync(request, ct)).ToActionResult(this);

    // POST /api/auth/logout — refresh token'ı iptal et
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(LogoutRequest request, CancellationToken ct)
    {
        await auth.LogoutAsync(currentUser.Id, request, ct);
        return NoContent();
    }

    // GET /api/auth/me — token'daki kullanıcı
    [HttpGet("me")]
    public async Task<ActionResult<UserResponse>> Me(CancellationToken ct)
        => (await users.GetByIdAsync(currentUser.Id, ct)).ToActionResult(this);
}
