using System.Threading;
using System.Threading.Tasks;

namespace Core.Utilities.MessageBrokers.RabbitMq;

public interface IMessageBrokerHelper
{
    /// <summary>Returns once the broker has stored the message; throws otherwise.</summary>
    Task QueueMessageAsync(string messageText, CancellationToken cancellationToken = default);
}
