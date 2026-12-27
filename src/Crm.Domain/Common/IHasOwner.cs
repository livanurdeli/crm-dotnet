namespace Crm.Domain.Common;

// Sahibi (satış temsilcisi) olan kayıtlar: Company ve Deal.
// Yetkilendirme "bu kaydı kim görebilir?" sorusunu OwnerId üzerinden cevaplar (bkz. Application/Common/Security).
// Contact ve Activity'nin ayrı sahibi yok; bağlı oldukları firmanın sahibine göre görünürler.
public interface IHasOwner
{
    int OwnerId { get; }
}
