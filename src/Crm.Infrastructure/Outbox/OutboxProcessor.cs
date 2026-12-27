using System.Text.Json;
using Crm.Application.Common.Events;
using Crm.Domain.Common;
using Crm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Crm.Infrastructure.Outbox;

// Arka plan servisi (BackgroundService): uygulama açıkken sürekli çalışır, birkaç saniyede bir outbox'ı boşaltır.
// Her mesaj KENDİ scope'unda ve transaction'ında işlenir: handler başarısız olursa yaptığı değişiklikler de geri alınır,
// diğer mesajlar etkilenmez.
// FOR UPDATE SKIP LOCKED: aynı anda birden çok uygulama örneği (sunucu) çalışsa bile bir mesajı sadece biri alır;
// diğerleri kilitli satırı beklemeden sıradakine geçer. Kuyruk tablosu için PostgreSQL'in standart deseni.
public sealed class OutboxProcessor(
    IServiceScopeFactory scopeFactory, TimeProvider clock, ILogger<OutboxProcessor> logger) : BackgroundService
{
    private const int MaxAttempts = 5;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Kuyrukta mesaj oldukça beklemeden devam et; boşalınca bir süre uyu
                while (await ProcessNextAsync(stoppingToken)) { }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Outbox işlenirken beklenmeyen hata");  // Veritabanı kısa süre erişilemezse servis ölmesin
            }
            try { await Task.Delay(PollInterval, clock, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    // Bir mesajı işler. İşlenecek mesaj yoksa false.
    public async Task<bool> ProcessNextAsync(CancellationToken ct)
    {
        Guid? failedId = null;
        string? failure = null;

        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var message = await db.OutboxMessages
                .FromSql($"""
                    SELECT * FROM outbox_messages
                    WHERE processed_at IS NULL AND attempts < {MaxAttempts}
                    ORDER BY occurred_at
                    LIMIT 1
                    FOR UPDATE SKIP LOCKED
                    """)
                .FirstOrDefaultAsync(ct);
            if (message is null)
                return false;

            try
            {
                await DispatchAsync(message, scope.ServiceProvider, ct);
                message.ProcessedAt = clock.GetUtcNow().UtcDateTime;
                await db.SaveChangesAsync(ct);      // Handler'ın değişiklikleri + "işlendi" işareti aynı transaction'da
                await tx.CommitAsync(ct);
                return true;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await tx.RollbackAsync(ct);          // Handler'ın yarım kalan işleri geri alınır
                failedId = message.Id;
                failure = ex.Message;
                logger.LogWarning(ex, "Outbox mesajı işlenemedi: {Type} {Id}", message.Type, message.Id);
            }
        }

        // Deneme sayısını temiz bir context'le artır (yukarıdaki geri alındı)
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            var errorText = failure!.Length > 2000 ? failure[..2000] : failure;
            await db.OutboxMessages.Where(m => m.Id == failedId)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.Attempts, m => m.Attempts + 1)
                                          .SetProperty(m => m.Error, errorText), ct);
        }
        return true;
    }

    private static async Task DispatchAsync(OutboxMessage message, IServiceProvider services, CancellationToken ct)
    {
        var eventType = typeof(IDomainEvent).Assembly.GetType(message.Type)
            ?? throw new InvalidOperationException($"Olay tipi bulunamadı: {message.Type}");
        var domainEvent = (IDomainEvent)JsonSerializer.Deserialize(message.Payload, eventType)!;

        // IDomainEventHandler<DealWonEvent> gibi kapalı generic tipi çalışma anında kur, DI'dan tüm handler'ları al
        var handlerType = typeof(IDomainEventHandler<>).MakeGenericType(eventType);
        var handle = handlerType.GetMethod(nameof(IDomainEventHandler<IDomainEvent>.HandleAsync))!;
        foreach (var handler in services.GetServices(handlerType))
            await (Task)handle.Invoke(handler, [domainEvent, ct])!;
    }
}
