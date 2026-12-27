using Crm.Domain.Common;

namespace Crm.Application.Common.Events;

// Bir domain event'e tepki veren sınıf. Aynı olayın birden çok handler'ı olabilir (bildirim, cache, e-posta...).
// Handler'lar arka planda (OutboxProcessor) ve HTTP isteği DIŞINDA çalışır: ICurrentUser yoktur, kim olduğunu
// olaydaki alanlardan bilir. Outbox "en az bir kez" teslim eder; aynı olay iki kez gelebilir → handler'lar
// idempotent yazılmalı (iki kez çalışınca zarar vermemeli).
public interface IDomainEventHandler<in TEvent> where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken ct);
}
