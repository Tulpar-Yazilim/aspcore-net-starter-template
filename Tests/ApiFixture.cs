using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Business.Security;
using Core.Entities.Concrete;
using Core.Enums;
using Core.Utilities.Mail;
using DataAccess;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.PostgreSql;
using Xunit;

[assembly: AssemblyFixture(typeof(Tests.ApiFixture))]

namespace Tests;

/// <summary>The real API over a throwaway PostgreSQL container, shared by every test.</summary>
public sealed class ApiFixture : WebApplicationFactory<WebAPI.Startup>, IAsyncLifetime
{
    public const string Password = "Sm0ke!Pass123";
    private const string IpHeader = "X-Test-Ip";
    private static int _nextIp;
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();

    /// <summary>Every mail the API sent.</summary>
    public Mailbox Mails { get; } = new();

    /// <summary>What SecurityLog wrote.</summary>
    public SecurityEventLog SecurityEvents { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        await WithDbAsync(db => db.Database.MigrateAsync());
    }

    public string MediaFolder =>
        System.IO.Path.Combine(Services.GetRequiredService<IWebHostEnvironment>().WebRootPath, "media");

    public async Task WithDbAsync(Func<AppDbContext, Task> action)
    {
        using var scope = Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureLogging(logging => logging.ClearProviders().AddProvider(SecurityEvents));
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string>
        {
            ["ConnectionStrings:Postgres"] = _postgres.GetConnectionString()
        }));
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<IStartupFilter, ClientIpFilter>();
            services.AddControllers().AddApplicationPart(typeof(FailureController).Assembly);
            services.AddSingleton<IMailService>(Mails); // registered last, so it replaces the real one
        });
    }

    /// <summary>A client with its own IP address, so tests do not share a rate-limit bucket.</summary>
    public HttpClient NewClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0"); // SecurityBlockMiddleware rejects tools
        var n = Interlocked.Increment(ref _nextIp);
        client.DefaultRequestHeaders.Add(IpHeader, $"10.0.{n / 256}.{n % 256}");
        return client;
    }

    public static string IpOf(HttpClient client) => client.DefaultRequestHeaders.GetValues(IpHeader).Single();

    /// <summary>Stores an account directly and returns it with a client that is logged in as it.</summary>
    public async Task<(HttpClient Client, Account Account)> LoginAsync(AccountType type = AccountType.User)
    {
        var client = NewClient();
        var account = new Account
        {
            Username = $"user-{Guid.NewGuid():N}",
            Password = BCrypt.Net.BCrypt.HashPassword(Password),
            AccountType = type,
            AccountStatus = AccountStatus.Active
        };
        await WithDbAsync(db =>
        {
            db.Accounts.Add(account);
            return db.SaveChangesAsync();
        });

        var tokens = await TokensAsync(await SignInAsync(client, account.Username));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.Token);
        return (client, account);
    }

    public static Task<HttpResponseMessage> SignInAsync(HttpClient client, string username,
        string password = Password, string code = null) =>
        client.PostAsJsonAsync("/api/account/login", new { username, password, deviceId = "test", twoFactorCode = code });

    /// <summary>The tokens in the response to login, register or refresh-token.</summary>
    public static async Task<(string Token, string RefreshToken)> TokensAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        var tokens = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken");
        return (tokens.GetProperty("token").GetString(), tokens.GetProperty("refreshToken").GetString());
    }

    public sealed class Mailbox : IMailService
    {
        private readonly ConcurrentQueue<EmailMessage> _mails = [];

        public Task SendAsync(EmailMessage emailMessage, CancellationToken cancellationToken = default)
        {
            _mails.Enqueue(emailMessage);
            return Task.CompletedTask;
        }

        public EmailMessage[] To(string address) => _mails.Where(x => x.ToAddresses[0].Address == address).ToArray();

        /// <summary>Waits for the given number of mails to an address and returns the token in the last one's link.</summary>
        public async Task<string> TokenAsync(string address, int count = 1)
        {
            for (var i = 0; i < 100 && To(address).Length < count; i++) await Task.Delay(50);
            var mails = To(address);
            Assert.Equal(count, mails.Length);
            return Regex.Match(mails[^1].Content, "token=([^\"&]+)\"").Groups[1].Value;
        }
    }

    public sealed record SecurityEvent(string Event, Guid? AccountId, string ClientIp, string Text);

    public sealed class SecurityEventLog : ILoggerProvider, ILogger
    {
        private readonly ConcurrentQueue<SecurityEvent> _events = [];

        public List<SecurityEvent> Of(Guid accountId) => _events.Where(x => x.AccountId == accountId).ToList();
        public List<SecurityEvent> From(string clientIp) => _events.Where(x => x.ClientIp == clientIp).ToList();

        public ILogger CreateLogger(string category) =>
            category == typeof(SecurityLog).FullName ? this : NullLogger.Instance;

        public void Log<TState>(LogLevel level, EventId id, TState state, Exception exception,
            Func<TState, Exception, string> formatter)
        {
            var fields = ((IEnumerable<KeyValuePair<string, object>>)state).ToDictionary(x => x.Key, x => x.Value);
            _events.Enqueue(new SecurityEvent((string)fields["SecurityEvent"], (Guid?)fields["AccountId"],
                (string)fields["ClientIp"], formatter(state, exception)));
        }

        public bool IsEnabled(LogLevel level) => true;
        public IDisposable BeginScope<TState>(TState state) => null;
        public void Dispose() { }
    }

    private sealed class ClientIpFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                if (IPAddress.TryParse(context.Request.Headers[IpHeader], out var ip))
                    context.Connection.RemoteIpAddress = ip;
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
