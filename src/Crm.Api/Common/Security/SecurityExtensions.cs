using System.Text;
using Crm.Application.Common.Security;
using Crm.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Crm.Api.Common.Security;

public static class SecurityExtensions
{
    // Authentication (kimsin?) + Authorization (ne yapabilirsin?) kayıtları.
    public static IServiceCollection AddApiSecurity(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddScoped<IResourceAuthorizer, ResourceAuthorizer>();
        // Scoped: Scoped olan IAccessScopeProvider'ı kullanıyor (Singleton olsaydı "captive dependency" olurdu)
        services.AddScoped<IAuthorizationHandler, OwnerAuthorizationHandler>();

        // ---------- AUTHENTICATION: JWT Bearer ----------
        // Her istekte "Authorization: Bearer <token>" başlığını okur; imza, issuer, audience ve süreyi doğrular.
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((options, jwtOptions) =>   // Token üretimiyle AYNI ayarları kullan
            {
                var jwt = jwtOptions.Value;
                options.MapInboundClaims = false;       // "sub", "role" adları olduğu gibi kalsın (uzun Microsoft URI'lerine çevrilmesin)
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),   // Varsayılan 5 dk; sunucu saatleri arasındaki küçük farklara tolerans
                    NameClaimType = "sub",
                    RoleClaimType = "role"                   // RequireRole / [Authorize(Roles=...)] bu claim'e bakar
                };
                // SignalR (Adım 12): tarayıcının WebSocket API'si "Authorization" başlığı gönderemez; token query string'de
                // gelir (?access_token=...). Sadece hub yolunda kabul ediyoruz: diğer endpoint'lerde token URL'de olmasın
                // (URL'ler loglara, tarayıcı geçmişine düşer).
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var token = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                            context.Token = token;
                        return Task.CompletedTask;
                    }
                };
            });

        // ---------- AUTHORIZATION: policy'ler ----------
        services.AddAuthorizationBuilder()
            // Fallback: [AllowAnonymous] olmayan HER endpoint giriş ister. Yeni bir controller'a [Authorize] yazmayı
            // unutmak onu herkese açmaz (güvenli varsayılan). Bu yüzden controller'larda tek tek [Authorize] yok.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.AdminOnly, p => p.RequireRole(Roles.Admin))
            .AddPolicy(Policies.CanAssignOwner, p => p.RequireRole(Roles.Admin, Roles.SalesManager))
            .AddPolicy(Policies.OwnsResource, p => p.AddRequirements(new OwnerRequirement()));

        return services;
    }
}
