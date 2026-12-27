using Crm.Application.Common.Paging;

namespace Crm.Application.Notifications;

public record NotificationResponse(long Id, string Type, string Title, string Message, string? Link, bool IsRead, DateTime CreatedAt);

public sealed class NotificationListQuery : PageQuery
{
    public bool UnreadOnly { get; init; }
}

public class NotificationListQueryValidator : FluentValidation.AbstractValidator<NotificationListQuery>
{
    public NotificationListQueryValidator() => this.AddPagingRules([]);
}

// Bağlı istemcilere anında gönderim. Gerçeği Api'de (SignalR IHubContext); Application SignalR'ı bilmez.
public interface IRealtimeNotifier
{
    Task SendToUserAsync(int userId, NotificationResponse notification, CancellationToken ct);
}
