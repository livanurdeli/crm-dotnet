namespace Crm.Domain.Enums;

// Aktivite türleri; veritabanında metin olarak saklanır (bkz. ActivityConfiguration).
public enum ActivityType
{
    Call,           // Telefon araması
    Meeting,        // Toplantı
    Email,          // E-posta
    Note            // Not
}
