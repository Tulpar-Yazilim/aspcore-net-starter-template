using System.Threading;
using System.Threading.Tasks;
using Core.Exceptions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Business.Adapters.SmsService;

/// <summary>
/// Placeholder until a provider is chosen: writes the message to the log in Development and fails everywhere else,
/// so nobody waits for a code that was never sent. Put the provider's call here.
/// </summary>
public class SmsServiceManager(IHostEnvironment environment, ILogger<SmsServiceManager> logger) : ISmsService
{
    public Task SendAsync(string phone, string text, CancellationToken cancellationToken = default)
    {
        if (!environment.IsDevelopment()) throw new ServiceUnavailableException("SmsNotConfigured");

        logger.LogInformation("SMS to {Phone}: {Text}", phone, text);
        return Task.CompletedTask;
    }
}
