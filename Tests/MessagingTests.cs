using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Business.Adapters.SmsService;
using Core.Exceptions;
using Core.Utilities.Mail;
using DotNet.Testcontainers.Builders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;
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
