using System.Text.Json;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Crm.Infrastructure.Outbox;

// SaveChanges'ten HEMEN ÖNCE çalışır: izlenen entity'lerin biriktirdiği domain event'leri outbox satırlarına çevirir.
// Outbox satırları aynı SaveChanges'in parçası olur → iş verisi ve olay ya birlikte yazılır ya hiç yazılmaz.
// Not: olaylar bu yüzden id'si bilinen (zaten kaydedilmiş) entity'lerde üretilmeli; yeni entity'nin id'si
// INSERT'ten sonra belli olur. Şimdiki olaylar (kazanıldı, atandı, teklif kabul) hep var olan kayıtlarda.
public sealed class DomainEventsToOutboxInterceptor(TimeProvider clock) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        if (eventData.Context is { } context)
            MoveEventsToOutbox(context);
        return base.SavingChangesAsync(eventData, result, ct);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is { } context)
            MoveEventsToOutbox(context);
        return base.SavingChanges(eventData, result);
    }

    private void MoveEventsToOutbox(DbContext context)
    {
        var entities = context.ChangeTracker.Entries<Entity>()
            .Select(e => e.Entity)
            .Where(e => e.GetDomainEvents().Count > 0)
            .ToList();

        foreach (var entity in entities)
        {
            foreach (var domainEvent in entity.GetDomainEvents())
            {
                context.Set<OutboxMessage>().Add(new OutboxMessage
                {
                    Id = Guid.CreateVersion7(),     // Zamana göre sıralı GUID: index'e sırayla eklenir
                    Type = domainEvent.GetType().FullName!,
                    Payload = JsonSerializer.Serialize(domainEvent, domainEvent.GetType()),
                    OccurredAt = clock.GetUtcNow().UtcDateTime
                });
            }
            entity.ClearDomainEvents();     // Bir sonraki SaveChanges aynı olayı tekrar yazmasın
        }
    }
}
