using Crm.Domain.Common;
using Crm.Domain.Enums;

namespace Crm.Domain.Entities;

// Lead = Potansiyel müşteri: henüz firma/kişi kaydı açılmamış bir ilgi (web formu, fuar kartı, gelen arama).
// Nitelikli bulunursa "dönüştürülür": tek işlemde Company + Contact (+ isteğe bağlı Deal) oluşur, lead Converted olur.
public class Lead : SoftDeletableEntity, IHasOwner
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string CompanyName { get; set; } = "";
    public string? Title { get; set; }          // Kişinin unvanı
    public string? Source { get; set; }         // Kaynak: "Web formu", "Fuar", "Referans"...
    public string? Notes { get; set; }
    public LeadStatus Status { get; private set; } = LeadStatus.New;
    public int OwnerId { get; set; }

    // Dönüşüm sonucu (izlenebilirlik: "bu müşteri hangi lead'den geldi?")
    public DateTime? ConvertedAt { get; private set; }
    public int? ConvertedCompanyId { get; private set; }
    public int? ConvertedContactId { get; private set; }
    public int? ConvertedDealId { get; private set; }

    public bool IsConverted => Status == LeadStatus.Converted;

    // Elle durum değişimi (New/Contacted/Qualified/Disqualified). Converted sadece dönüşümle olur.
    public DomainError? ChangeStatus(LeadStatus status)
    {
        if (IsConverted)
            return new DomainError("Dönüştürülmüş lead değiştirilemez.");
        if (status == LeadStatus.Converted)
            return new DomainError("Lead'i dönüştürmek için /convert endpoint'ini kullanın.");
        Status = status;
        return null;
    }

    public DomainError? CanConvert() => Status switch
    {
        LeadStatus.Converted => new DomainError("Lead zaten dönüştürülmüş."),
        LeadStatus.Disqualified => new DomainError("Elenmiş (Disqualified) lead dönüştürülemez; önce durumunu değiştirin."),
        _ => null
    };

    public void MarkConverted(int companyId, int contactId, int? dealId, DateTime now)
    {
        Status = LeadStatus.Converted;
        ConvertedAt = now;
        ConvertedCompanyId = companyId;
        ConvertedContactId = contactId;
        ConvertedDealId = dealId;
    }
}
