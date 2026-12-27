namespace Crm.Application.Common.Security;

// Kullanıcılarla ilgili, yetkilendirmenin ihtiyaç duyduğu sorgular. Kullanıcılar Identity tablolarında durur
// (Infrastructure); Application onlara bu küçük interface üzerinden erişir.
public interface IUserDirectory
{
    // Bu müdürün ekibindeki temsilcilerin id'leri (users.manager_id = managerId)
    Task<int[]> GetTeamMemberIdsAsync(int managerId, CancellationToken ct);

    Task<bool> ExistsAsync(int userId, CancellationToken ct);

    // id → "Ad Soyad" (audit geçmişi, raporlar)
    Task<IReadOnlyDictionary<int, string>> GetDisplayNamesAsync(int[] userIds, CancellationToken ct);

    // Bildirim/e-posta için: ad, e-posta, müdür
    Task<IReadOnlyDictionary<int, UserContact>> GetContactsAsync(int[] userIds, CancellationToken ct);
}

public sealed record UserContact(int Id, string FullName, string? Email, int? ManagerId);
