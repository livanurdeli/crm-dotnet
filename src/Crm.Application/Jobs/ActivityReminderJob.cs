using Crm.Application.Common.Abstractions;
using Crm.Application.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Crm.Application.Jobs;

// Her dakika: önümüzdeki 15 dakika içinde zamanı gelen, tamamlanmamış aktiviteler için firma sahibine anlık bildirim.
// ReminderSentAt ile işaretlenir → aynı aktivite için iki kez hatırlatma gitmez (job iki kez çalışsa bile: idempotent).
// Job'lar Hangfire'ı bilmez: sadece RunAsync metodu olan sıradan sınıflar. Zamanlamayı Infrastructure yapar.
public sealed class ActivityReminderJob(
    IAppDbContext db, INotificationService notifications, TimeProvider clock, ILogger<ActivityReminderJob> logger)
{
    public static readonly TimeSpan Lead = TimeSpan.FromMinutes(15);

    public async Task RunAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var until = now.Add(Lead);
        var due = await db.Activities
            .Where(a => !a.IsCompleted && a.ReminderSentAt == null && a.DueAt >= now && a.DueAt <= until)
            .Select(a => new { Activity = a, OwnerId = a.Company.OwnerId, CompanyName = a.Company.Name })
            .ToListAsync(ct);

        foreach (var item in due)
        {
            var minutes = Math.Max(1, (int)Math.Round((item.Activity.DueAt - now).TotalMinutes));
            await notifications.NotifyAsync(item.OwnerId, "ActivityReminder", "Yaklaşan aktivite",
                $"{minutes} dk sonra: {item.Activity.Subject} ({item.CompanyName})", $"/activities/{item.Activity.Id}", ct);
            item.Activity.ReminderSentAt = now;
        }
        if (due.Count > 0)
        {
            await db.SaveChangesAsync(ct);
            logger.LogInformation("{Count} aktivite için hatırlatma gönderildi", due.Count);
        }
    }
}
