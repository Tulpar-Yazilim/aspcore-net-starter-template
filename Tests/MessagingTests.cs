using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Business.Adapters.SmsService;
using Core.Exceptions;
using Core.Utilities.Mail;
using Core.Utilities.MessageBrokers.RabbitMq;
using DotNet.Testcontainers.Builders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.RabbitMq;
using Xunit;

namespace Tests;

public class MailTests
{
    [Fact]
    public async Task Mail_arrives_with_its_content_after_signing_in()
    {
        await using var server = new ContainerBuilder("axllent/mailpit:v1.27")
            .WithPortBinding(1025, true).WithPortBinding(8025, true)
            .WithEnvironment("MP_SMTP_AUTH", "app:secret")
            .WithEnvironment("MP_SMTP_AUTH_ALLOW_INSECURE", "true")
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(8025).ForPath("/readyz")))
            .Build();
        await server.StartAsync();
        MailManager Mail(string password, bool tls = false) => new(Settings.From(new()
        {
            ["EmailConfiguration:SmtpServer"] = server.Hostname,
            ["EmailConfiguration:SmtpPort"] = server.GetMappedPublicPort(1025).ToString(),
            ["EmailConfiguration:UseTls"] = tls.ToString(),
            ["EmailConfiguration:SenderName"] = "App",
            ["EmailConfiguration:SenderEmail"] = "app@test.io",
            ["EmailConfiguration:UserName"] = "app",
            ["EmailConfiguration:Password"] = password
        }));
        var message = new EmailMessage
        {
            ToAddresses = [new EmailAddress { Name = "Jo", Address = "jo@test.io" }],
            Subject = "Save {0}%", Content = "<b>Merhaba</b>"
        };

        await Mail("secret").SendAsync(message);
        await Assert.ThrowsAsync<MailKit.Security.AuthenticationException>(() => Mail("wrong").SendAsync(message));
        await Assert.ThrowsAsync<NotSupportedException>(() => Mail("secret", tls: true).SendAsync(message));

        using var http = new HttpClient();
        var api = $"http://{server.Hostname}:{server.GetMappedPublicPort(8025)}/api/v1";
        var inbox = await http.GetFromJsonAsync<JsonElement>($"{api}/messages");
        var id = Assert.Single(inbox.GetProperty("messages").EnumerateArray()).GetProperty("ID").GetString();
        var mail = await http.GetFromJsonAsync<JsonElement>($"{api}/message/{id}");
        Assert.Equal("Save {0}%", mail.GetProperty("Subject").GetString());
        Assert.Contains("<b>Merhaba</b>", mail.GetProperty("HTML").GetString());
        Assert.Equal("app@test.io", mail.GetProperty("From").GetProperty("Address").GetString());
    }
}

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

public class SmsTests
{
    [Fact]
    public async Task Sms_without_a_provider_fails_instead_of_pretending()
    {
        SmsServiceManager Sms(string environment) => new(new HostingEnvironment { EnvironmentName = environment },
            NullLogger<SmsServiceManager>.Instance);

        await Sms("Development").SendAsync("+90", "code");
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => Sms("Production").SendAsync("+90", "code"));
    }
}

internal static class Settings
{
    public static IConfiguration From(Dictionary<string, string> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();
}
