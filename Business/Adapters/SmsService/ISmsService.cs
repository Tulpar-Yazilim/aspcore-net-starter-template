using System.Threading;
using System.Threading.Tasks;

namespace Business.Adapters.SmsService;

public interface ISmsService
{
    /// <summary>Returns once the provider has accepted the message; throws otherwise.</summary>
    Task SendAsync(string phone, string text, CancellationToken cancellationToken = default);
}
