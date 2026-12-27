using Crm.Application.Common.Paging;

namespace Crm.Application.Notifications;

public record NotificationResponse(long Id, string Type, string Title, string Message, string? Link, bool IsRead, DateTime CreatedAt);

// Tipli yanıtlar: anonim nesne (Task<object>) OpenAPI dokümanında şemasız görünüyordu
public record UnreadCountResponse(int Count);
public record MarkAllReadResponse(int Updated);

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
