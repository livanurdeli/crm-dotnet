using Crm.Application.Common.Results;

namespace Crm.Application.Users;

// Kullanıcı sorguları ve yönetimi. Gerçeği Infrastructure'da (UserManager'a ihtiyaç duyduğu için).
public interface IUserService
{
    // Admin herkesi, müdür kendini ve ekibini, temsilci sadece kendini görür
    Task<IReadOnlyList<UserResponse>> GetAllAsync(CancellationToken ct);
    Task<Result<UserResponse>> GetByIdAsync(int id, CancellationToken ct);
    Task<Result> ChangeRoleAsync(int id, ChangeRoleRequest request, CancellationToken ct);
    Task<Result> SetManagerAsync(int id, SetManagerRequest request, CancellationToken ct);
}
