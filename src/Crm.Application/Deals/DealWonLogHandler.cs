using Crm.Application.Common.Events;
using Crm.Domain.Events;
using Microsoft.Extensions.Logging;

namespace Crm.Application.Deals;

// En basit handler: kazanılan fırsatı loga yaz. Olay altyapısının çalıştığını görmek için;
// sonraki adımlarda dashboard cache'i (Adım 11) ve bildirimler (Adım 12) aynı olaya ayrı handler'larla bağlanır.
public sealed class DealWonLogHandler(ILogger<DealWonLogHandler> logger) : IDomainEventHandler<DealWonEvent>
{
    public Task HandleAsync(DealWonEvent e, CancellationToken ct)
    {
        logger.LogInformation("Fırsat kazanıldı: #{DealId} {Amount} {Currency} (sahip {OwnerId})",
            e.DealId, e.Amount, e.Currency, e.OwnerId);
        return Task.CompletedTask;
    }
}
