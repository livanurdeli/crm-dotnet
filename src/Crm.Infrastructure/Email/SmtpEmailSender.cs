using Crm.Application.Common.Email;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Crm.Infrastructure.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1025;               // Mailpit
    public bool UseSsl { get; set; }                    // Gerçek SMTP'de true (STARTTLS / 587)
    public string? UserName { get; set; }
    public string? Password { get; set; }               // GİZLİ: User Secrets / ortam değişkeni (Email__Password)
    public string FromAddress { get; set; } = "crm@crm.local";
    public string FromName { get; set; } = "CRM";
}

// MailKit ile SMTP gönderimi. Her gönderimde bağlan-gönder-kapat: düşük hacimde basit ve güvenli.
// Çok yüksek hacimde bağlantı havuzu veya bir e-posta servisi (SES, SendGrid) API'si tercih edilir.
public sealed class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken ct)
    {
        var o = options.Value;
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(o.FromName, o.FromAddress));
        mime.To.Add(MailboxAddress.Parse(message.To));
        mime.Subject = message.Subject;

        var body = new BodyBuilder { HtmlBody = message.HtmlBody };
        foreach (var attachment in message.Attachments ?? [])
            body.Attachments.Add(attachment.FileName, attachment.Content, ContentType.Parse(attachment.ContentType));
        mime.Body = body.ToMessageBody();

        using var client = new SmtpClient();
        await client.ConnectAsync(o.Host, o.Port, o.UseSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.None, ct);
        if (!string.IsNullOrEmpty(o.UserName))
            await client.AuthenticateAsync(o.UserName, o.Password ?? "", ct);
        await client.SendAsync(new SendRequest(mime), ct);       // MailKit 5: gönderim bir "istek" nesnesiyle
        await client.DisconnectAsync(true, ct);
        logger.LogInformation("E-posta gönderildi: {To} — {Subject}", message.To, message.Subject);
    }
}
