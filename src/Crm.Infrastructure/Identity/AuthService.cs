using Crm.Application.Auth;
using Crm.Application.Common.Results;
using Crm.Application.Common.Security;
using Crm.Application.Users;
using Crm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Crm.Infrastructure.Identity;

public sealed class AuthService(
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    CrmDbContext db,
    TokenService tokens,
    TimeProvider clock,
    ILogger<AuthService> logger) : IAuthService
{
    // Kullanıcı yok / şifre yanlış ayrımı yapılmaz: "bu e-posta kayıtlı mı?" bilgisi dışarı sızmasın
    private const string InvalidCredentials = "E-posta veya şifre hatalı.";

    public async Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var user = new AppUser
        {
            UserName = request.Email.Trim(),
            Email = request.Email.Trim(),
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim()
        };

        // Kullanıcı + rol TEK transaction'da: rol eklenemezse (ör. roller seed edilmemiş) rolsüz kullanıcı kalmasın.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // CreateAsync şifreyi hash'ler (PBKDF2, rastgele salt, 100.000+ tur). Düz şifre hiçbir yerde saklanmaz.
        var created = await userManager.CreateAsync(user, request.Password);
        if (!created.Succeeded)
            return ToValidationError(created);

        // Kendi kendine kayıt olan herkes temsilci olarak başlar; müdür/admin rolünü sadece Admin verir.
        var roleAdded = await userManager.AddToRoleAsync(user, Roles.SalesRep);
        if (!roleAdded.Succeeded)
            throw new InvalidOperationException($"Yeni kullanıcıya rol atanamadı: {string.Join(" ", roleAdded.Errors.Select(e => e.Description))}");
        var response = await IssueTokensAsync(user, Roles.SalesRep, ct);
        await transaction.CommitAsync(ct);
        logger.LogInformation("Yeni kullanıcı kaydı: {UserId}", user.Id);
        return response;
    }

    public async Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
            return Error.Unauthorized(InvalidCredentials);

        // lockoutOnFailure: true → her yanlış şifre AccessFailedCount'u artırır; sınır aşılınca hesap kilitlenir
        var check = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (check.IsLockedOut)
        {
            logger.LogWarning("Kilitli hesaba giriş denemesi: {UserId}", user.Id);
            return Error.Unauthorized("Çok fazla hatalı deneme yapıldı; hesap geçici olarak kilitlendi. Daha sonra tekrar deneyin.");
        }
        if (!check.Succeeded)
            return Error.Unauthorized(InvalidCredentials);

        return await IssueTokensAsync(user, await GetRoleAsync(user), ct);
    }

    public async Task<Result<AuthResponse>> RefreshAsync(RefreshRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var hash = TokenService.Hash(request.RefreshToken);
        var stored = await db.RefreshTokens.Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (stored is null)
            return Error.Unauthorized("Geçersiz refresh token.");

        // İptal edilmiş bir token TEKRAR kullanılıyorsa token çalınmış olabilir (gerçek sahibi yeniledikten sonra
        // saldırgan eskisini deniyor ya da tersi). Önlem: kullanıcının tüm aktif token'larını iptal et → herkes yeniden giriş yapar.
        if (stored.RevokedAt is not null)
        {
            logger.LogWarning("İptal edilmiş refresh token tekrar kullanıldı; kullanıcının tüm oturumları kapatılıyor: {UserId}", stored.UserId);
            await db.RefreshTokens
                .Where(t => t.UserId == stored.UserId && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
            return Error.Unauthorized("Geçersiz refresh token.");
        }

        if (stored.ExpiresAt <= now)
            return Error.Unauthorized("Refresh token'ın süresi dolmuş; tekrar giriş yapın.");
        if (await userManager.IsLockedOutAsync(stored.User))
            return Error.Unauthorized("Hesap kilitli.");

        // Rotation: her yenilemede eski token iptal edilir, yenisi verilir. Bir refresh token sadece BİR kez kullanılır.
        var response = await IssueTokensAsync(stored.User, await GetRoleAsync(stored.User), ct, replacing: stored);
        return response;
    }

    public async Task LogoutAsync(int userId, LogoutRequest request, CancellationToken ct)
    {
        // Sadece kendi token'ını iptal edebilirsin. Token bulunamasa da hata dönmüyoruz (logout idempotent).
        var hash = TokenService.Hash(request.RefreshToken);
        await db.RefreshTokens
            .Where(t => t.TokenHash == hash && t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, clock.GetUtcNow().UtcDateTime), ct);
        // Not: access token (JWT) süresi dolana kadar (en fazla 15 dk) geçerli kalır; JWT durumsuzdur, sunucu onu "iptal" edemez.
    }

    private async Task<AuthResponse> IssueTokensAsync(AppUser user, string role, CancellationToken ct, RefreshToken? replacing = null)
    {
        var (accessToken, accessExpiresAt) = tokens.CreateAccessToken(user, role);
        var (refreshToken, refreshHash, refreshExpiresAt) = tokens.CreateRefreshToken();
        var now = clock.GetUtcNow().UtcDateTime;

        if (replacing is not null)
        {
            replacing.RevokedAt = now;
            replacing.ReplacedByTokenHash = refreshHash;
        }

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshHash,
            CreatedAt = now,
            ExpiresAt = refreshExpiresAt
        });
        await db.SaveChangesAsync(ct);          // İptal + yeni token aynı transaction'da

        return new AuthResponse(accessToken, accessExpiresAt, refreshToken, refreshExpiresAt,
            new UserResponse(user.Id, user.Email ?? "", user.FirstName, user.LastName, role, user.ManagerId));
    }

    private async Task<string> GetRoleAsync(AppUser user) =>
        (await userManager.GetRolesAsync(user)).FirstOrDefault() ?? Roles.SalesRep;

    // Identity hataları (şifre kuralları, e-posta kullanımda) → alan bazında 400
    private static Error ToValidationError(IdentityResult result)
    {
        // Kullanıcı adı = e-posta olduğu için Identity aynı sorunu iki kez bildirir (DuplicateUserName + DuplicateEmail);
        // Distinct ile tek mesaja indiriyoruz.
        var details = result.Errors
            .GroupBy(e => e.Code.StartsWith("Password") ? "Password" : "Email")
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).Distinct().ToArray());
        return Error.Validation(details);
    }
}
