namespace Crm.Application.Common.Email;

// E-posta gönderimi. Gerçeği Infrastructure'da (MailKit + SMTP). Geliştirmede SMTP sunucusu Mailpit:
// gerçek kimseye gitmez, http://localhost:8025'te görünür. Testte sahte bir IEmailSender verilir.
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct);
}

public sealed record EmailMessage(
    string To,
    string Subject,
    string HtmlBody,
    IReadOnlyList<EmailAttachment>? Attachments = null);

public sealed record EmailAttachment(string FileName, string ContentType, byte[] Content);
