using Crm.Application.Dashboard;
using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Hybrid;

namespace Crm.Infrastructure.Reporting;

// CACHE INVALIDATION: bir fırsat eklendi/değişti/silindi ise dashboard cache'indeki her şey ("dashboard" etiketi) geçersiz.
// Kaba ama doğru: hangi rakamın hangi fırsattan etkilendiğini hesaplamak (hangi temsilci, hangi ay, hangi para birimi)
// hataya açık; fırsat yazmaları okumalardan çok daha seyrek, bir sonraki istekte yeniden hesaplanması ucuz.
// Kayıt BAŞARIYLA yazıldıktan SONRA (SavedChanges) temizlenir: önce temizleyip sonra kayıt patlarsa boşuna temizlemiş oluruz,
// daha kötüsü, arada gelen bir istek eski veriyi tekrar cache'e koyabilir.
// Not: ExecuteUpdate/ham SQL (toplu seed) bu interceptor'ı tetiklemez; TTL (10 dk) son güvencedir.
public sealed class DashboardCacheInvalidationInterceptor(HybridCache cache) : SaveChangesInterceptor
{
    private bool _dealsChanged;   // Scoped: her DbContext'in kendi örneği → alan güvenli

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        _dealsChanged |= eventData.Context?.ChangeTracker.Entries<Deal>()
            .Any(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted) == true;
        return base.SavingChangesAsync(eventData, result, ct);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken ct = default)
    {
        if (_dealsChanged)
        {
            _dealsChanged = false;
            await cache.RemoveByTagAsync(DashboardService.CacheTag, ct);
        }
        return await base.SavedChangesAsync(eventData, result, ct);
    }
}
