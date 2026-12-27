using Crm.Application.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Crm.Api.Hubs;

// SIGNALR HUB: istemciyle sunucu arasında açık kalan bağlantı (WebSocket; desteklenmezse Server-Sent Events / long polling).
// HTTP'de istemci sorar, sunucu cevaplar; burada sunucu istediği an istemciye mesaj İTEBİLİR.
// Bağlanmak: ws://localhost:5018/hubs/notifications?access_token=<JWT>  (tarayıcı WebSocket'e başlık ekleyemediği için
// token query string'de gelir; bkz. SecurityExtensions OnMessageReceived). İstemci "notification" mesajlarını dinler.
// İstemciden sunucuya çağrı yok: hub sadece "kanal". Bildirimi INotificationService üretir, IRealtimeNotifier buraya iter.
[Authorize]
public sealed class NotificationHub : Hub
{
    public const string Path = "/hubs/notifications";
    public const string NotificationMethod = "notification";
}

// Application'ın IRealtimeNotifier'ı → SignalR. Clients.User(id): o kullanıcının TÜM açık bağlantıları (iki sekme, telefon...).
// Kullanıcı kimliği SubUserIdProvider'dan ("sub" claim'i) gelir.
public sealed class SignalRRealtimeNotifier(IHubContext<NotificationHub> hub) : IRealtimeNotifier
{
    public Task SendToUserAsync(int userId, NotificationResponse notification, CancellationToken ct) =>
        hub.Clients.User(userId.ToString()).SendAsync(NotificationHub.NotificationMethod, notification, ct);
}

// SignalR varsayılan olarak kullanıcıyı ClaimTypes.NameIdentifier ile tanır; biz claim adlarını kısa tutuyoruz ("sub").
public sealed class SubUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) => connection.User?.FindFirst("sub")?.Value;
}
