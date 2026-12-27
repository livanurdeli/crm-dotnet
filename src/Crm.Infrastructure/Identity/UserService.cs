using Crm.Application.Common.Results;
using Crm.Application.Common.Security;
using Crm.Application.Users;
using Crm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Crm.Infrastructure.Identity;

// Kullanıcı listeleme ve (Admin için) rol / müdür atama. Controller'da "AdminOnly" policy de var;
// burada da kontrol ediyoruz ki servis başka yerden çağrılsa bile kural delinmesin (defense in depth).
public sealed class UserService(
    CrmDbContext db,
    UserManager<AppUser> userManager,
    ICurrentUser currentUser,
    IAccessScopeProvider scopes) : IUserService
{
    public async Task<IReadOnlyList<UserResponse>> GetAllAsync(CancellationToken ct)
    {
        var scope = await scopes.GetAsync(ct);      // Admin: herkes, müdür: kendisi + ekibi, temsilci: kendisi
        IQueryable<AppUser> visible = db.Users;
        if (!scope.All)
        {
            var ids = scope.OwnerIds;               // Koşul C#'ta: admin'e filtre yok (bkz. QueryableSecurityExtensions)
            visible = visible.Where(u => ids.Contains(u.Id));
        }
        return await UsersWithRole(visible.OrderBy(u => u.FirstName).ThenBy(u => u.LastName)).ToListAsync(ct);
    }

    public async Task<Result<UserResponse>> GetByIdAsync(int id, CancellationToken ct)
    {
        var user = await UsersWithRole(db.Users.Where(u => u.Id == id)).FirstOrDefaultAsync(ct);
        if (user is null)
            return Error.NotFound("Kullanıcı", id);
        var scope = await scopes.GetAsync(ct);
        return scope.Allows(id) ? user : Error.Forbidden();
    }

    public async Task<Result> ChangeRoleAsync(int id, ChangeRoleRequest request, CancellationToken ct)
    {
        if (currentUser.Role != Roles.Admin)
            return Error.Forbidden();
        if (id == currentUser.Id)
            return Error.BusinessRule("Kendi rolünüzü değiştiremezsiniz (sistemde admin kalmayabilir).");

        var user = await userManager.FindByIdAsync(id.ToString());
        if (user is null)
            return Error.NotFound("Kullanıcı", id);

        // Her kullanıcının TEK rolü var: eskileri kaldır, yenisini ekle. Üç adım TEK transaction'da ve her adımın sonucu
        // kontrol ediliyor: önceden sonuçlar yok sayılıyordu; ekleme başarısız olursa kullanıcı rolsüz kalabiliyordu.
        var current = await userManager.GetRolesAsync(user);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var removed = await userManager.RemoveFromRolesAsync(user, current);
        if (!removed.Succeeded)
            return IdentityErrors.ToBusinessRule(removed);
        var added = await userManager.AddToRoleAsync(user, request.Role);
        if (!added.Succeeded)
            return IdentityErrors.ToBusinessRule(added);

        // Müdürlükten alınan kişinin ekibi dağılır: ona bağlı temsilcilerin müdür bağlantısını kaldır
        if (current.Contains(Roles.SalesManager) && request.Role != Roles.SalesManager)
            await db.Users.Where(u => u.ManagerId == id).ExecuteUpdateAsync(s => s.SetProperty(u => u.ManagerId, (int?)null), ct);
        await transaction.CommitAsync(ct);

        // Not: kullanıcının elindeki access token eski rolü 15 dk'ya kadar taşır; yeni rol bir sonraki yenilemede gelir.
        return Result.Success();
    }

    public async Task<Result> SetManagerAsync(int id, SetManagerRequest request, CancellationToken ct)
    {
        if (currentUser.Role != Roles.Admin)
            return Error.Forbidden();

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null)
            return Error.NotFound("Kullanıcı", id);

        if (request.ManagerId is { } managerId)
        {
            if (managerId == id)
                return Error.BusinessRule("Kullanıcı kendi müdürü olamaz.");
            var manager = await userManager.FindByIdAsync(managerId.ToString());
            if (manager is null || !await userManager.IsInRoleAsync(manager, Roles.SalesManager))
                return Error.BusinessRule($"Kullanıcı (id: {managerId}) bulunamadı veya satış müdürü değil.");
        }

        user.ManagerId = request.ManagerId;
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    // Kullanıcı + rolü tek sorguda (user_roles ve roles tablolarına JOIN).
    // Filtre ve sıralama Select'ten ÖNCE verilmeli: EF, constructor'la oluşturulan DTO'nun alanlarına göre
    // Where/OrderBy'ı SQL'e çeviremez (çevirmeye çalışınca çalışma anında hata verir).
    private IQueryable<UserResponse> UsersWithRole(IQueryable<AppUser> users) =>
        users.AsNoTracking().Select(u => new UserResponse(
            u.Id,
            u.Email ?? "",
            u.FirstName,
            u.LastName,
            db.UserRoles.Where(ur => ur.UserId == u.Id)
                .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name)
                .FirstOrDefault() ?? Roles.SalesRep,
            u.ManagerId));
}
