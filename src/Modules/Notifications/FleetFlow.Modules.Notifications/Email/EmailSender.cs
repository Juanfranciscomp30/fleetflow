using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace FleetFlow.Modules.Notifications.Email;

internal sealed record EmailAttachment(string FileName, string ContentType, byte[] Content);

/// <summary>Correo a enviar. <paramref name="Bcc"/>: destinatarios ocultos (un solo envío para todos, sin que se vean entre sí).</summary>
internal sealed record EmailMessage(string? To, string Subject, string Body, IReadOnlyList<EmailAttachment> Attachments, IReadOnlyList<string>? Bcc = null);

internal interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

/// <summary>Envío por SMTP con <see cref="SmtpClient"/> de .NET: suficiente para Mailpit y para un SMTP transaccional.</summary>
internal sealed class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var smtp = options.Value;
        using var client = new SmtpClient(smtp.Host, smtp.Port) { EnableSsl = smtp.EnableSsl };
        if (!string.IsNullOrEmpty(smtp.UserName))
        {
            client.Credentials = new NetworkCredential(smtp.UserName, smtp.Password);
        }

        using var mail = new MailMessage { From = new MailAddress(smtp.From), Subject = message.Subject, Body = message.Body };
        if (!string.IsNullOrEmpty(message.To))
        {
            mail.To.Add(message.To);
        }

        foreach (var bcc in message.Bcc ?? [])
        {
            mail.Bcc.Add(bcc);
        }

        var streams = new List<MemoryStream>();
        try
        {
            foreach (var attachment in message.Attachments)
            {
                var stream = new MemoryStream(attachment.Content);
                streams.Add(stream);
                mail.Attachments.Add(new Attachment(stream, attachment.FileName, attachment.ContentType));
            }

            await client.SendMailAsync(mail, cancellationToken);
        }
        finally
        {
            streams.ForEach(s => s.Dispose());
        }
    }
}
