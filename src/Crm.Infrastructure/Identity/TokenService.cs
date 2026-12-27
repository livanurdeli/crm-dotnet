using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Crm.Infrastructure.Identity;

// JWT access token ve refresh token üretir.
public sealed class TokenService(IOptions<JwtOptions> options, TimeProvider clock)
{
    private readonly JwtOptions _jwt = options.Value;

    public (string Token, DateTime ExpiresAt) CreateAccessToken(AppUser user, string role)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expiresAt = now.AddMinutes(_jwt.AccessTokenMinutes);

        // JWT = header.payload.signature (Base64Url). Payload şifreli DEĞİLDİR, sadece imzalıdır:
        // herkes okuyabilir (jwt.io), ama Key'i bilmeden değiştiremez. Bu yüzden içine gizli bilgi konmaz.
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _jwt.Issuer,
            Audience = _jwt.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expiresAt,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),       // "sub": kullanıcı id
                new Claim(JwtRegisteredClaimNames.Email, user.Email ?? ""),
                new Claim(JwtRegisteredClaimNames.Name, $"{user.FirstName} {user.LastName}"),
                new Claim("role", role),                                          // [Authorize(Roles=...)] bunu okur
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()) // Token'a özgü id
            ]),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Key)), SecurityAlgorithms.HmacSha256)
        };

        return (new JsonWebTokenHandler().CreateToken(descriptor), expiresAt);
    }

    // Refresh token: 64 baytlık kriptografik rastgele değer. Tahmin edilemez; JWT değildir, içinde bilgi yoktur.
    public (string Token, string Hash, DateTime ExpiresAt) CreateRefreshToken()
    {
        var token = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));
        return (token, Hash(token), clock.GetUtcNow().UtcDateTime.AddDays(_jwt.RefreshTokenDays));
    }

    // Veritabanında token değil hash'i tutulur; gelen token'ı aynı şekilde hash'leyip ararız.
    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
