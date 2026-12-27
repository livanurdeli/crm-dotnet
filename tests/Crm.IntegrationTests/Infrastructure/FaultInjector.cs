using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Crm.IntegrationTests.Infrastructure;

// Hata enjeksiyonu: "belirli türde bir kayıt eklenirken veritabanı hata verirse ne olur?" sorusunu sınamak için.
// Örn. lead dönüşümünde firma ve kişi eklendikten SONRA fırsat eklenirken hata → transaction hepsini geri almalı.
public sealed class FaultInjector : SaveChangesInterceptor
{
    private Type? _failOnInsertOf;

    public IDisposable FailWhenInserting<T>()
    {
        _failOnInsertOf = typeof(T);
        return new Reset(this);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        if (_failOnInsertOf is { } type && eventData.Context!.ChangeTracker.Entries()
                .Any(e => e.State == EntityState.Added && e.Entity.GetType() == type))
            throw new InvalidOperationException($"Test: {type.Name} eklenirken yapay hata");
        return base.SavingChangesAsync(eventData, result, ct);
    }

    private sealed class Reset(FaultInjector owner) : IDisposable
    {
        public void Dispose() => owner._failOnInsertOf = null;
    }
}
