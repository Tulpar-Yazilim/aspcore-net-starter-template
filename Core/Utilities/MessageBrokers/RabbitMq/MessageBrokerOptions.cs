using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace Core.Utilities.MessageBrokers.RabbitMq;

public class MessageBrokerOptions
{
    public string HostName { get; set; }
    public int Port { get; set; } = AmqpTcpEndpoint.UseDefaultPort;
    public string UserName { get; set; }
    public string Password { get; set; }
    public string QueueName { get; set; }

    internal static MessageBrokerOptions From(IConfiguration configuration) =>
        configuration.GetSection("MessageBrokerOptions").Get<MessageBrokerOptions>();

    /// <summary>The client reconnects by itself after an interruption.</summary>
    internal Task<IConnection> ConnectAsync(CancellationToken cancellationToken) => new ConnectionFactory
    {
        HostName = HostName, Port = Port, UserName = UserName, Password = Password
    }.CreateConnectionAsync(cancellationToken);

    /// <summary>Publisher and consumer must declare the queue identically. It survives a broker restart.</summary>
    internal Task DeclareQueueAsync(IChannel channel, CancellationToken cancellationToken) =>
        channel.QueueDeclareAsync(QueueName, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: cancellationToken);
}
