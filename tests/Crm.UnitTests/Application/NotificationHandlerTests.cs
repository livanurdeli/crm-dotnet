using Crm.Application.Common.Email;
using Crm.Application.Common.Security;
using Crm.Application.Notifications;
using Crm.Domain.Events;
using NSubstitute;

namespace Crm.UnitTests.Application;

public class NotificationHandlerTests
{
    private static readonly DateTime Now = new(2027, 1, 15, 10, 0, 0, DateTimeKind.Utc);
    private readonly INotificationService _notifications = Substitute.For<INotificationService>();
    private readonly IUserDirectory _users = Substitute.For<IUserDirectory>();
    private readonly IEmailSender _email = Substitute.For<IEmailSender>();

    private void GivenUsers(params UserContact[] users) =>
        _users.GetContactsAsync(Arg.Any<int[]>(), Arg.Any<CancellationToken>())
              .Returns(users.ToDictionary(u => u.Id));

    [Fact]
    public async Task DealAssigned_NotifiesAndEmailsNewOwner()
    {
        GivenUsers(new UserContact(5, "Ayşe Yılmaz", "ayse@crm.local", 2), new UserContact(2, "Tuna Kaya", null, null));
        var handler = new DealAssignedNotificationHandler(_notifications, _users, _email);

        await handler.HandleAsync(new DealAssignedEvent(10, "ERP <projesi>", 5, 3, 2, Now), CancellationToken.None);

        await _notifications.Received(1).NotifyAsync(5, "DealAssigned", Arg.Any<string>(),
            Arg.Is<string>(m => m.Contains("Tuna Kaya")), "/deals/10", Arg.Any<CancellationToken>());
        // Başlıktaki HTML e-posta gövdesinde kaçışlanmalı (HTML enjeksiyonu yok)
        await _email.Received(1).SendAsync(
            Arg.Is<EmailMessage>(m => m.To == "ayse@crm.local" && m.HtmlBody.Contains("ERP &lt;projesi&gt;")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DealAssigned_ToSelf_SendsNothing()
    {
        var handler = new DealAssignedNotificationHandler(_notifications, _users, _email);

        await handler.HandleAsync(new DealAssignedEvent(10, "ERP", NewOwnerId: 5, PreviousOwnerId: 3, AssignedById: 5, Now), CancellationToken.None);

        await _notifications.DidNotReceiveWithAnyArgs().NotifyAsync(default, default!, default!, default!, default, default);
        await _email.DidNotReceiveWithAnyArgs().SendAsync(default!, default);
    }

    [Fact]
    public async Task DealAssigned_OwnerWithoutEmail_OnlyNotifies()
    {
        GivenUsers(new UserContact(5, "Ayşe Yılmaz", null, 2));
        var handler = new DealAssignedNotificationHandler(_notifications, _users, _email);

        await handler.HandleAsync(new DealAssignedEvent(10, "ERP", 5, 3, 2, Now), CancellationToken.None);

        await _notifications.ReceivedWithAnyArgs(1).NotifyAsync(default, default!, default!, default!, default, default);
        await _email.DidNotReceiveWithAnyArgs().SendAsync(default!, default);
    }

    [Fact]
    public async Task DealWon_NotifiesOwnersManager()
    {
        GivenUsers(new UserContact(5, "Ayşe Yılmaz", "ayse@crm.local", ManagerId: 2));
        var handler = new DealWonNotificationHandler(_notifications, _users);

        await handler.HandleAsync(new DealWonEvent(10, 5, 1, 1500m, "TRY", Now), CancellationToken.None);

        await _notifications.Received(1).NotifyAsync(2, "DealWon", Arg.Any<string>(), Arg.Any<string>(), "/deals/10", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DealWon_OwnerWithoutManager_NotifiesNobody()
    {
        GivenUsers(new UserContact(5, "Ayşe Yılmaz", null, ManagerId: null));
        var handler = new DealWonNotificationHandler(_notifications, _users);

        await handler.HandleAsync(new DealWonEvent(10, 5, 1, 1500m, "TRY", Now), CancellationToken.None);

        await _notifications.DidNotReceiveWithAnyArgs().NotifyAsync(default, default!, default!, default!, default, default);
    }
}
