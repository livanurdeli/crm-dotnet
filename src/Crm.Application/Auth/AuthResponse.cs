using Crm.Application.Users;

namespace Crm.Application.Auth;

// Giriş/kayıt/yenileme sonrası dönen token çifti.
// - AccessToken: kısa ömürlü JWT (15 dk). Her istekte "Authorization: Bearer <token>" başlığıyla gönderilir.
// - RefreshToken: uzun ömürlü (7 gün), rastgele bir dize. Sadece /api/auth/refresh'e gönderilir, yeni çift alınır.
public record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    UserResponse User);
