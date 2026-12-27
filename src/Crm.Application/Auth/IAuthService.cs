using Crm.Application.Common.Results;

namespace Crm.Application.Auth;

// Kayıt, giriş, token yenileme ve çıkış. Gerçeği Infrastructure'da (Identity + JWT).
public interface IAuthService
{
    Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct);
    Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct);
    Task<Result<AuthResponse>> RefreshAsync(RefreshRequest request, CancellationToken ct);
    Task LogoutAsync(int userId, LogoutRequest request, CancellationToken ct);
}
