namespace Crm.Application.Common.Security;

// "Bu kullanıcı hangi sahiplerin kayıtlarını görebilir?" sorusunun cevabı.
// - All = true           → Admin: her şey
// - OwnerIds = [5]       → Temsilci: sadece kendi kayıtları
// - OwnerIds = [3, 5, 6] → Müdür: kendisi + ekibi
// Listeler sorguya Where olarak eklenir (VisibleTo), tek kayıt erişimleri Allows ile kontrol edilir: kural TEK yerde.
public sealed record AccessScope(bool All, int[] OwnerIds)
{
    public static readonly AccessScope Everything = new(true, []);

    public bool Allows(int ownerId) => All || OwnerIds.Contains(ownerId);
}
