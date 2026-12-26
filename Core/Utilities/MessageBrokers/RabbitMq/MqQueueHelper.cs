using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace Core.Utilities.MessageBrokers.RabbitMq;

/// <summary>Register as a singleton: it keeps one connection open.</summary>
public sealed class MqQueueHelper(IConfiguration configuration) : IMessageBrokerHelper, IAsyncDisposable
{
    private readonly MessageBrokerOptions _options = MessageBrokerOptions.From(configuration);
    private readonly SemaphoreSlim _connecting = new(1);
    private IConnection _connection;

    public async Task QueueMessageAsync(string messageText, CancellationToken cancellationToken = default)
    {
        var connection = await GetConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken);
        await _options.DeclareQueueAsync(channel, cancellationToken);
        await channel.BasicPublishAsync(string.Empty, _options.QueueName, mandatory: true,
            new BasicProperties { Persistent = true }, Encoding.UTF8.GetBytes(messageText), cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection != null) await _connection.DisposeAsync();
        _connecting.Dispose();
    }

    private async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken)
    {
        await _connecting.WaitAsync(cancellationToken);
        try
        {
            return _connection ??= await _options.ConnectAsync(cancellationToken);
        }
        finally
        {
            _connecting.Release();
        }
    }
}
