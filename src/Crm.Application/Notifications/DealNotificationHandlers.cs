using System.Net;
using Crm.Application.Common.Email;
using Crm.Application.Common.Events;
using Crm.Application.Common.Security;
using Crm.Domain.Events;

namespace Crm.Application.Notifications;

// Fırsat başka temsilciye atandı → yeni sahibine anlık bildirim + e-posta.
// Outbox üzerinden çalışır: atama kaydedildiyse bildirim MUTLAKA gönderilir (sunucu o an çökse bile yeniden açılınca);
// atama geri alındıysa (hata) bildirim hiç gitmez. "Önce kaydet, sonra e-posta at" kodundaki tutarsızlık yok.
public sealed class DealAssignedNotificationHandler(
    INotificationService notifications, IUserDirectory users, IEmailSender email) : IDomainEventHandler<DealAssignedEvent>
{
    public async Task HandleAsync(DealAssignedEvent e, CancellationToken ct)
    {
        if (e.NewOwnerId == e.AssignedById)
            return;                                         // Kendine atadıysan kendine bildirim gitmesin

        var people = await users.GetContactsAsync([e.NewOwnerId, e.AssignedById], ct);
        var assignedBy = people.GetValueOrDefault(e.AssignedById)?.FullName ?? "Bir yönetici";

        await notifications.NotifyAsync(e.NewOwnerId, "DealAssigned",
            "Size bir fırsat atandı", $"{assignedBy} \"{e.DealTitle}\" fırsatını size atadı.", $"/deals/{e.DealId}", ct);

        if (people.GetValueOrDefault(e.NewOwnerId) is { Email: { } to } owner)
            await email.SendAsync(new EmailMessage(to, $"Size bir fırsat atandı: {e.DealTitle}",
                $"<p>Merhaba {WebUtility.HtmlEncode(owner.FullName)},</p>" +
                $"<p><b>{WebUtility.HtmlEncode(assignedBy)}</b> <b>{WebUtility.HtmlEncode(e.DealTitle)}</b> fırsatını size atadı.</p>"), ct);
    }
}

// Fırsat kazanıldı → temsilcinin müdürüne bildirim
public sealed class DealWonNotificationHandler(INotificationService notifications, IUserDirectory users)
    : IDomainEventHandler<DealWonEvent>
{
    public async Task HandleAsync(DealWonEvent e, CancellationToken ct)
    {
        var people = await users.GetContactsAsync([e.OwnerId], ct);
        if (people.GetValueOrDefault(e.OwnerId) is not { ManagerId: { } managerId } owner)
            return;
        await notifications.NotifyAsync(managerId, "DealWon", "Ekibinizden kazanılan fırsat",
            $"{owner.FullName} {e.Amount:N2} {e.Currency} tutarında bir fırsat kazandı.", $"/deals/{e.DealId}", ct);
    }
}
