using Crm.Domain.Common;

namespace Crm.Domain.Events;

// Fırsat kazanıldı. Dinleyenler: dashboard cache'i, bildirim, ileride komisyon hesabı...
public sealed record DealWonEvent(int DealId, int OwnerId, int CompanyId, decimal Amount, string Currency, DateTime OccurredAt) : IDomainEvent;

// Fırsat başka bir temsilciye atandı (Adım 12: yeni sahibine anlık bildirim).
public sealed record DealAssignedEvent(int DealId, string DealTitle, int NewOwnerId, int PreviousOwnerId, int AssignedById, DateTime OccurredAt) : IDomainEvent;
