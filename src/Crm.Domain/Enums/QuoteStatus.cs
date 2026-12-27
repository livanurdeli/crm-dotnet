namespace Crm.Domain.Enums;

// Teklif durumları: Taslak → Gönderildi → Kabul / Red. Sadece taslak düzenlenebilir.
public enum QuoteStatus
{
    Draft,
    Sent,
    Accepted,
    Rejected
}
