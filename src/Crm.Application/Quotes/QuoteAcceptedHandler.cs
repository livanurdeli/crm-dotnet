using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Events;
using Crm.Domain.Enums;
using Crm.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Crm.Application.Quotes;

// Teklif kabul edildi → fırsatın tutarı teklifin KDV hariç net toplamı olur ve fırsat "Kazanıldı"ya geçer.
// Kural yine Deal.ChangeStage'den geçer (kısa yol yok); bu da DealWonEvent üretir → dashboard, müdüre bildirim...
// Olaylar zincirleme akar: QuoteAccepted → (bu handler) → DealWon → (diğer handler'lar).
// Idempotent: fırsat zaten kazanılmışsa (olay ikinci kez geldiyse) hiçbir şey yapmaz.
public sealed class QuoteAcceptedHandler(IAppDbContext db, ILogger<QuoteAcceptedHandler> logger)
    : IDomainEventHandler<QuoteAcceptedEvent>
{
    public async Task HandleAsync(QuoteAcceptedEvent e, CancellationToken ct)
    {
        var deal = await db.Deals.FirstOrDefaultAsync(d => d.Id == e.DealId, ct);
        if (deal is null || deal.Stage == DealStage.Won)
            return;

        if (deal.Stage == DealStage.Lost)
        {
            // Kaybedilen fırsat doğrudan kazanılamaz (domain kuralı): önce yeniden aç. Kabul edilmiş teklif bunu haklı çıkarır.
            deal.ChangeStage(DealStage.Negotiation, null, e.AcceptedById, e.OccurredAt);
        }
        deal.Amount = e.NetTotal;
        deal.Currency = e.Currency;
        if (deal.ChangeStage(DealStage.Won, null, e.AcceptedById, e.OccurredAt) is { } error)
        {
            logger.LogWarning("Teklif #{QuoteId} kabul edildi ama fırsat #{DealId} kazanılamadı: {Error}", e.QuoteId, e.DealId, error.Message);
            return;
        }
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Teklif #{QuoteId} kabul edildi → fırsat #{DealId} kazanıldı ({Amount} {Currency})",
            e.QuoteId, e.DealId, e.NetTotal, e.Currency);
    }
}
