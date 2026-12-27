using System.Net;
using System.Text;
using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Email;
using Crm.Application.Common.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Crm.Application.Jobs;

// Her sabah 09:00 (Türkiye saati): o gün yapılacak (tamamlanmamış) aktiviteleri her temsilciye TEK e-postayla gönder.
public sealed class DailyAgendaJob(
    IAppDbContext db, IUserDirectory users, IEmailSender email, TimeProvider clock, ILogger<DailyAgendaJob> logger)
{
    public async Task RunAsync(CancellationToken ct)
    {
        // "Bugün" Türkiye'de bugün: 00:00–24:00 TSİ aralığını UTC'ye çevir (veritabanında UTC saklanıyor)
        var localToday = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Istanbul).Date;
        var fromUtc = TimeZoneInfo.ConvertTimeToUtc(localToday, Istanbul);
        var toUtc = TimeZoneInfo.ConvertTimeToUtc(localToday.AddDays(1), Istanbul);

        var activities = await db.Activities.AsNoTracking()
            .Where(a => !a.IsCompleted && a.DueAt >= fromUtc && a.DueAt < toUtc)
            .OrderBy(a => a.DueAt)
            .Select(a => new { a.Subject, a.Type, a.DueAt, CompanyName = a.Company.Name, OwnerId = a.Company.OwnerId })
            .ToListAsync(ct);
        if (activities.Count == 0)
            return;

        var byOwner = activities.GroupBy(a => a.OwnerId).ToList();
        var contacts = await users.GetContactsAsync(byOwner.Select(g => g.Key).ToArray(), ct);
        var sent = 0;
        foreach (var group in byOwner)
        {
            if (contacts.GetValueOrDefault(group.Key) is not { Email: { } to } user)
                continue;
            var html = new StringBuilder()
                .Append($"<p>Günaydın {WebUtility.HtmlEncode(user.FullName)}, bugün {group.Count()} aktiviteniz var:</p><table cellpadding=\"6\">");
            foreach (var a in group)
                html.Append($"<tr><td><b>{TimeZoneInfo.ConvertTimeFromUtc(a.DueAt, Istanbul):HH:mm}</b></td>")
                    .Append($"<td>{a.Type}</td><td>{WebUtility.HtmlEncode(a.Subject)}</td><td>{WebUtility.HtmlEncode(a.CompanyName)}</td></tr>");
            html.Append("</table>");
            await email.SendAsync(new EmailMessage(to, $"Bugünkü aktiviteleriniz ({localToday:dd.MM.yyyy})", html.ToString()), ct);
            sent++;
        }
        logger.LogInformation("Günlük ajanda: {Users} kullanıcıya e-posta gönderildi ({Activities} aktivite)", sent, activities.Count);
    }

    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
}
