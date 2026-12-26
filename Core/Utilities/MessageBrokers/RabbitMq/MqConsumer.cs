using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Core.Utilities.MessageBrokers.RabbitMq;

/// <summary>
/// Handles the messages of the configured queue while the application runs. Derive from it and register the class
/// with services.AddHostedService. It is a singleton: create a scope in HandleAsync for the DbContext.
/// </summary>
public abstract class MqConsumer(IConfiguration configuration, ILogger<MqConsumer> logger) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);
    private readonly MessageBrokerOptions _options = MessageBrokerOptions.From(configuration);

    /// <summary>A message can arrive twice, so handling it again must do no harm.</summary>
    protected abstract Task HandleAsync(string message, CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var connection = await ConnectAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await _options.DeclareQueueAsync(channel, stoppingToken);
        await channel.BasicQosAsync(0, prefetchCount: 10, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                await HandleAsync(Encoding.UTF8.GetString(delivery.Body.Span), stoppingToken);
                await channel.BasicAckAsync(delivery.DeliveryTag, false, stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                // ponytail: one retry, then the message is dropped. Give the queue a dead-letter exchange to keep them.
                logger.LogError(e, "Message failed, {Outcome}.", delivery.Redelivered ? "dropped" : "will be retried");
                await channel.BasicNackAsync(delivery.DeliveryTag, false, requeue: !delivery.Redelivered, stoppingToken);
            }
        };
        await channel.BasicConsumeAsync(_options.QueueName, autoAck: false, consumer, stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    /// <summary>The broker may start after the application.</summary>
    private async Task<IConnection> ConnectAsync(CancellationToken stoppingToken)
    {
        while (true)
            try
            {
                return await _options.ConnectAsync(stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(e, "RabbitMQ is not reachable, next attempt in {Delay}.", RetryDelay);
                await Task.Delay(RetryDelay, stoppingToken);
            }
    }
}
