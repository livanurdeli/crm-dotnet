namespace Crm.Domain.Enums;

// Potansiyel müşteri (lead) durumları. Lead henüz müşteri değildir: bir form, fuar, telefon kaydı.
public enum LeadStatus
{
    New,            // Yeni geldi
    Contacted,      // İletişime geçildi
    Qualified,      // Nitelikli: gerçek bir satış fırsatı var
    Disqualified,   // Elendi (bütçe yok, yanlış kişi...)
    Converted       // Müşteriye dönüştürüldü (firma + kişi + fırsat oluştu); artık değiştirilemez
}
