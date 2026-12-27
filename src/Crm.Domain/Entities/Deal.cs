using Crm.Domain.Common;
using Crm.Domain.Enums;
using Crm.Domain.Events;

namespace Crm.Domain.Entities;

// Deal = Satış fırsatı: bir firmaya yapılması umulan satış. Satış hunisinde aşama aşama ilerler.
// Aşama artık serbestçe atanmaz: ChangeStage kuralları uygular (state machine), her geçişi tarihçeye yazar
// ve kazanılınca DealWonEvent üretir. Kural domain'de olduğu için veritabanı/HTTP olmadan test edilebilir (Adım 15).
public class Deal : SoftDeletableEntity, IHasOwner
{
    public string Title { get; set; } = "";
    public decimal Amount { get; set; }         // Para için ASLA double/float kullanma: yuvarlama hatası yapar. decimal(18,2)
    public string Currency { get; set; } = "TRY";  // ISO 4217 kodu: TRY, USD, EUR
    public DealStage Stage { get; private set; } = DealStage.New;   // Dışarıdan sadece ChangeStage ile değişir
    public string? LostReason { get; private set; }
    public DateTime? ClosedAt { get; private set; }  // Won/Lost olduğu an (dashboard: "bu ay kazanılan")
    public bool IsOverdue { get; set; }         // Açık ve beklenen kapanış tarihi geçmiş (her gece OverdueDealsJob işaretler)
    public DateOnly? ExpectedCloseDate { get; set; }  // Sadece tarih (saat yok) → PostgreSQL "date" kolonu

    // Optimistic concurrency token: PostgreSQL'in her satırda tuttuğu sistem kolonu xmin (satırı son değiştiren
    // transaction'ın numarası). UPDATE ... WHERE id = @id AND xmin = @okunanVersion; 0 satır etkilenirse başkası
    // araya girmiş demektir → DbUpdateConcurrencyException → 409. Kolon eklemeye gerek yok, her UPDATE'te kendisi değişir.
    public uint Version { get; set; }

    public int OwnerId { get; private set; }    // Fırsatın sahibi (temsilci); firmanın sahibinden farklı olabilir

    public int CompanyId { get; set; }          // Zorunlu: her fırsat bir firmaya ait
    public Company Company { get; set; } = null!;

    public int? ContactId { get; set; }         // Opsiyonel ("int?"): muhatap kişi belli olmayabilir
    public Contact? Contact { get; set; }

    public List<Activity> Activities { get; set; } = [];
    public List<DealStageHistory> StageHistory { get; set; } = [];

    // Yeni fırsat: her zaman "New" aşamasında başlar, tarihçenin ilk satırı (null → New) yazılır.
    public static Deal Open(int companyId, int? contactId, string title, decimal amount, string currency,
                            DateOnly? expectedCloseDate, int ownerId, DateTime now)
    {
        var deal = new Deal
        {
            CompanyId = companyId,
            ContactId = contactId,
            Title = title,
            Amount = amount,
            Currency = currency,
            ExpectedCloseDate = expectedCloseDate,
            OwnerId = ownerId,
            CreatedAt = now
        };
        deal.StageHistory.Add(new DealStageHistory { FromStage = null, ToStage = DealStage.New, ChangedById = ownerId, ChangedAt = now });
        return deal;
    }

    public bool IsClosed => Stage is DealStage.Won or DealStage.Lost;

    // Aşama geçiş kuralları:
    //   - Aynı aşamaya geçiş anlamsız
    //   - Kazanıldı SON durumdur: geri dönülemez (fatura kesilmiş, komisyon ödenmiş olabilir)
    //   - Kaybedildi için sebep zorunlu (huni analizinde "neden kaybediyoruz?")
    //   - Kaybedilen fırsat yeniden açılabilir (açık bir aşamaya), ama doğrudan Kazanıldı yapılamaz
    // Kural ihlalinde DomainError döner, entity DEĞİŞMEZ.
    public DomainError? ChangeStage(DealStage to, string? lostReason, int changedById, DateTime now)
    {
        if (!Enum.IsDefined(to))
            return new DomainError($"Geçersiz aşama: {to}.");
        if (to == Stage)
            return new DomainError($"Fırsat zaten '{Stage}' aşamasında.");
        if (Stage == DealStage.Won)
            return new DomainError("Kazanılmış bir fırsatın aşaması değiştirilemez.");
        if (Stage == DealStage.Lost && to == DealStage.Won)
            return new DomainError("Kaybedilen fırsat doğrudan kazanılamaz; önce açık bir aşamaya alın.");
        if (to == DealStage.Lost && string.IsNullOrWhiteSpace(lostReason))
            return new DomainError("Fırsatı 'Kaybedildi' yapmak için sebep zorunlu.");

        var from = Stage;
        Stage = to;
        LostReason = to == DealStage.Lost ? lostReason!.Trim() : null;
        ClosedAt = to is DealStage.Won or DealStage.Lost ? now : null;   // Yeniden açılırsa kapanış tarihi silinir

        StageHistory.Add(new DealStageHistory
        {
            DealId = Id, FromStage = from, ToStage = to, Note = LostReason, ChangedById = changedById, ChangedAt = now
        });

        if (to == DealStage.Won)
            Raise(new DealWonEvent(Id, OwnerId, CompanyId, Amount, Currency, now));
        return null;
    }

    // Sahip değişimi (yetki kontrolü Application'da): olay yeni sahibine bildirim gönderilmesini sağlar (Adım 12).
    public void AssignTo(int newOwnerId, int assignedById, DateTime now)
    {
        if (newOwnerId == OwnerId)
            return;
        var previous = OwnerId;
        OwnerId = newOwnerId;
        Raise(new DealAssignedEvent(Id, Title, newOwnerId, previous, assignedById, now));
    }

    // Seed ve toplu yükleme gibi kural dışı senaryolar için (geçmiş veriyi olduğu gibi yazmak). Uygulama kodu kullanmaz.
    public void SetStateForSeed(DealStage stage, DateTime? closedAt, string? lostReason, int ownerId)
    {
        Stage = stage;
        ClosedAt = closedAt;
        LostReason = lostReason;
        OwnerId = ownerId;
    }
}
