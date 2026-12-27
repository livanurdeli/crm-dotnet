using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Paging;
using Crm.Application.Common.Results;
using Crm.Application.Common.Security;
using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Notifications;

public interface INotificationService
{
    // Bildirim oluştur: veritabanına yaz + kullanıcı bağlıysa anında gönder. Handler'lar ve job'lar çağırır.
    Task NotifyAsync(int userId, string type, string title, string message, string? link, CancellationToken ct);

    Task<PagedResult<NotificationResponse>> GetMineAsync(NotificationListQuery query, CancellationToken ct);
    Task<int> GetUnreadCountAsync(CancellationToken ct);
    Task<Result> MarkReadAsync(long id, CancellationToken ct);
    Task<int> MarkAllReadAsync(CancellationToken ct);
}

public sealed class NotificationService(
    IAppDbContext db, ICurrentUser currentUser, IRealtimeNotifier realtime, TimeProvider clock) : INotificationService
{
    public async Task NotifyAsync(int userId, string type, string title, string message, string? link, CancellationToken ct)
    {
        var notification = new Notification
        {
            UserId = userId, Type = type, Title = title, Message = message, Link = link,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };
        db.Notifications.Add(notification);
        await db.SaveChangesAsync(ct);
        // Önce kaydet, sonra gönder: istemci bildirime tıklayıp listeyi yenilediğinde kayıt orada olsun.
        // Gönderim başarısız olursa (kullanıcı bağlı değil) sorun yok: bir sonraki girişte listeden görür.
        await realtime.SendToUserAsync(userId, ToResponse(notification), ct);
    }

    public async Task<PagedResult<NotificationResponse>> GetMineAsync(NotificationListQuery query, CancellationToken ct)
    {
        var userId = currentUser.Id;
        var items = db.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        if (query.UnreadOnly)
            items = items.Where(n => !n.IsRead);
        return await items.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Select(n => new NotificationResponse(n.Id, n.Type, n.Title, n.Message, n.Link, n.IsRead, n.CreatedAt))
            .ToPagedResultAsync(query, ct);
    }

    public Task<int> GetUnreadCountAsync(CancellationToken ct)
    {
        var userId = currentUser.Id;
        return db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead, ct);
    }

    public async Task<Result> MarkReadAsync(long id, CancellationToken ct)
    {
        var notification = await db.Notifications.FirstOrDefaultAsync(n => n.Id == id, ct);
        if (notification is null || notification.UserId != currentUser.Id)
            return Error.NotFound("Bildirim", id);      // Başkasının bildirimi için 403 değil 404: varlığını bile söyleme
        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(ct);
        }
        return Result.Success();
    }

    public Task<int> MarkAllReadAsync(CancellationToken ct)
    {
        var userId = currentUser.Id;
        var now = clock.GetUtcNow().UtcDateTime;
        // Toplu güncelleme: tek SQL, satır satır yüklemeye gerek yok
        return db.Notifications.Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true).SetProperty(n => n.ReadAt, now), ct);
    }

    private static NotificationResponse ToResponse(Notification n) =>
        new(n.Id, n.Type, n.Title, n.Message, n.Link, n.IsRead, n.CreatedAt);
}
