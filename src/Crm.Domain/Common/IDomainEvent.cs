namespace Crm.Domain.Common;

// İşaretleyici arayüz. Olaylar geçmiş zamanla adlandırılır (DealWon, QuoteAccepted): olmuş bitmiş bir gerçek.
// Değişmez (immutable) record olarak yazılır; JSON'a çevrilip outbox'ta saklanabilecek basit alanlar taşır (entity değil, id).
public interface IDomainEvent
{
    DateTime OccurredAt { get; }
}
