using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using MimeKit;
using MimeKit.Text;

namespace Core.Utilities.Mail;

public class MailManager(IConfiguration configuration) : IMailService
{
    public async Task SendAsync(EmailMessage emailMessage, CancellationToken cancellationToken = default)
    {
        var settings = configuration.GetSection("EmailConfiguration").Get<EmailConfiguration>();

        using var message = new MimeMessage();
        message.To.AddRange(emailMessage.ToAddresses.Select(x => new MailboxAddress(x.Name, x.Address)));
        message.From.AddRange(emailMessage.FromAddresses.Select(x => new MailboxAddress(x.Name, x.Address)));
        if (message.From.Count == 0) message.From.Add(new MailboxAddress(settings.SenderName, settings.SenderEmail));
        message.Subject = emailMessage.Subject;
        message.Body = new TextPart(TextFormat.Html) { Text = emailMessage.Content };

        var security = !settings.UseTls ? SecureSocketOptions.None
            : settings.SmtpPort == 465 ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls; // fails rather than sending the password unencrypted
        using var client = new SmtpClient();
        await client.ConnectAsync(settings.SmtpServer, settings.SmtpPort, security, cancellationToken);
        if (!string.IsNullOrEmpty(settings.UserName))
            await client.AuthenticateAsync(settings.UserName, settings.Password, cancellationToken);
        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}
