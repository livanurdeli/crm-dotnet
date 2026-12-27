using Crm.Domain.Common;

namespace Crm.Domain.Events;

// Müşteri teklifi kabul etti → fırsat otomatik "Kazanıldı" (handler: Application/Quotes/QuoteAcceptedHandler)
public sealed record QuoteAcceptedEvent(int QuoteId, int DealId, decimal NetTotal, string Currency, int AcceptedById, DateTime OccurredAt) : IDomainEvent;
