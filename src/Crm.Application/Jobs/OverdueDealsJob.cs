using Crm.Application.Common.Abstractions;
using Crm.Application.Notifications;
using Crm.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Crm.Application.Jobs;

// Her gece: kapanış tarihi geçmiş AÇIK fırsatları "gecikmiş" işaretle, sahiplerine TEK özet bildirim gönder.
// Tarihi ileri alınan veya kapanan fırsatların işaretini kaldır. Set-based (ExecuteUpdate): 100.000 fırsatta da tek SQL;
// change tracker'a yüklemek gerekmez. (Bilinçli olarak audit'e düşmez: sistem işi, iş verisi değişmiyor.)
public sealed class OverdueDealsJob(
    IAppDbContext db, INotificationService notifications, TimeProvider clock, ILogger<OverdueDealsJob> logger)
{
    public async Task RunAsync(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Istanbul).DateTime);

        var cleared = await db.Deals
            .Where(d => d.IsOverdue && (d.Stage == DealStage.Won || d.Stage == DealStage.Lost
                                        || d.ExpectedCloseDate == null || d.ExpectedCloseDate >= today))
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.IsOverdue, false), ct);

        var newlyOverdue = db.Deals.Where(d => !d.IsOverdue && d.Stage != DealStage.Won && d.Stage != DealStage.Lost
                                               && d.ExpectedCloseDate < today);
        // Kime kaç fırsat? (işaretlemeden ÖNCE say: sonra "yeni" olanları ayırt edemeyiz)
        var perOwner = await newlyOverdue.GroupBy(d => d.OwnerId)
            .Select(g => new { OwnerId = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        var marked = await newlyOverdue.ExecuteUpdateAsync(s => s.SetProperty(d => d.IsOverdue, true), ct);

        foreach (var owner in perOwner)
            await notifications.NotifyAsync(owner.OwnerId, "DealsOverdue", "Kapanış tarihi geçen fırsatlar",
                $"{owner.Count} fırsatınızın beklenen kapanış tarihi geçti. Tarihi güncelleyin veya fırsatı kapatın.",
                "/deals?isOverdue=true", ct);

        logger.LogInformation("Gecikmiş fırsatlar: {Marked} yeni işaretlendi, {Cleared} işaret kaldırıldı", marked, cleared);
    }

    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
}
