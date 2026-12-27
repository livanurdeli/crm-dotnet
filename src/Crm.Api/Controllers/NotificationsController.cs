using Crm.Api.Common.Results;
using Crm.Application.Common.Paging;
using Crm.Application.Notifications;
using Microsoft.AspNetCore.Mvc;

namespace Crm.Api.Controllers;

// Kullanıcının kendi bildirimleri (zil). Anlık olanlar SignalR ile gelir; bu endpoint'ler geçmişi ve okundu bilgisini yönetir.
[ApiController]
[Route("api/notifications")]
public class NotificationsController(INotificationService notifications) : ControllerBase
{
    // GET /api/notifications?unreadOnly=true&page=1
    [HttpGet]
    public async Task<PagedResult<NotificationResponse>> GetMine([FromQuery] NotificationListQuery query, CancellationToken ct)
        => await notifications.GetMineAsync(query, ct);

    // GET /api/notifications/unread-count — zildeki sayı
    [HttpGet("unread-count")]
    public async Task<UnreadCountResponse> GetUnreadCount(CancellationToken ct)
        => new(await notifications.GetUnreadCountAsync(ct));

    // POST /api/notifications/5/read
    [HttpPost("{id:long}/read")]
    public async Task<IActionResult> MarkRead(long id, CancellationToken ct)
        => (await notifications.MarkReadAsync(id, ct)).ToActionResult(this);

    // POST /api/notifications/read-all
    [HttpPost("read-all")]
    public async Task<MarkAllReadResponse> MarkAllRead(CancellationToken ct)
        => new(await notifications.MarkAllReadAsync(ct));
}
