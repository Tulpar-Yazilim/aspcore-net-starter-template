using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Utilities.MessageBrokers.RabbitMq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.RabbitMq;
using Xunit;

namespace Tests;

public class RabbitMqTests
{
    [Fact]
    public async Task Messages_wait_for_the_consumer_and_a_failed_one_is_retried_once()
    {
        await using var broker = new RabbitMqBuilder("rabbitmq:4-alpine").Build();
        await broker.StartAsync();
        var uri = new Uri(broker.GetConnectionString());
        var configuration = Settings.From(new()
        {
            ["MessageBrokerOptions:HostName"] = uri.Host,
            ["MessageBrokerOptions:Port"] = uri.Port.ToString(),
            ["MessageBrokerOptions:UserName"] = uri.UserInfo.Split(':')[0],
            ["MessageBrokerOptions:Password"] = uri.UserInfo.Split(':')[1],
            ["MessageBrokerOptions:QueueName"] = "orders"
        });

        await using var publisher = new MqQueueHelper(configuration);
        await publisher.QueueMessageAsync("poison");
        await publisher.QueueMessageAsync("ığüşöç");

        using var consumer = new Recorder(configuration);
        await consumer.StartAsync(default);
        await consumer.WaitForAsync(3);
        await consumer.StopAsync(default);

        Assert.Equal(2, consumer.Received.Count(x => x == "poison"));
        Assert.Equal(1, consumer.Received.Count(x => x == "ığüşöç"));
        Assert.Contains("orders\t0", (await broker.ExecAsync(["rabbitmqctl", "list_queues", "-q"])).Stdout);
    }

    private sealed class Recorder(IConfiguration configuration)
        : MqConsumer(configuration, NullLogger<MqConsumer>.Instance)
    {
        public ConcurrentQueue<string> Received { get; } = [];

        protected override Task HandleAsync(string message, CancellationToken cancellationToken)
        {
            Received.Enqueue(message);
            return message == "poison" ? throw new InvalidOperationException() : Task.CompletedTask;
        }

        public async Task WaitForAsync(int count)
        {
            for (var i = 0; i < 100 && Received.Count < count; i++) await Task.Delay(100);
            await Task.Delay(300); // time for the last acknowledgement, and for a message too many
        }
    }
}
