using System.Threading;
using System.Threading.Tasks;

namespace Core.Utilities.Mail;

public interface IMailService
{
    /// <summary>Returns once the server has accepted the message; throws otherwise.</summary>
    Task SendAsync(EmailMessage emailMessage, CancellationToken cancellationToken = default);
}
