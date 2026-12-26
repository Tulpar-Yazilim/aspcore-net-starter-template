using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Core.Entities.Concrete;
using Core.Enums;
using DataAccess;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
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
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string>
        {
            ["ConnectionStrings:Postgres"] = _postgres.GetConnectionString()
        }));
        builder.ConfigureServices(services => services.AddSingleton<IStartupFilter, ClientIpFilter>());
    }

    /// <summary>A client with its own IP address, so tests do not share a rate-limit bucket.</summary>
    public HttpClient NewClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0"); // SecurityBlockMiddleware rejects tools
        var n = System.Threading.Interlocked.Increment(ref _nextIp);
        client.DefaultRequestHeaders.Add(IpHeader, $"10.0.{n / 256}.{n % 256}");
        return client;
    }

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
