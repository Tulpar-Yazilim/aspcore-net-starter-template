using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading.Tasks;
using Business.Helpers;
using Business.Jobs;
using Core.Entities.Concrete;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Tests;

public class HubTests(ApiFixture api)
{
    [Fact]
    public async Task A_user_with_two_devices_is_one_user()
    {
        var (watcher, _) = await api.LoginAsync();
        var (phone, account) = await api.LoginAsync();
        await using var watching = await ConnectAsync(watcher);
        var seen = Record(watching, account.Username, "user_online", "user_offline");

        var first = await ConnectAsync(phone);
        var second = await ConnectAsync(phone);
        var messages = new[] { Record(first, null, "note"), Record(second, null, "note") };
        using (var scope = api.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ISignalRClientHelper>()
                .SendToUserAsync(account.Username, "note", new { username = "x" });
        await UntilAsync(() => messages.All(x => x.Count == 1));

        await first.DisposeAsync();
        await Task.Delay(300);
        Assert.Equal(["user_online"], seen); // still there with the second device
        await second.DisposeAsync();
        await UntilAsync(() => seen.Count == 2);
        Assert.Equal(["user_online", "user_offline"], seen);
    }

    [Fact]
    public async Task Ending_a_session_closes_its_connection_and_no_other()
    {
        var (phone, account) = await api.LoginAsync();
        var laptop = api.NewClient();
        var tokens = await ApiFixture.TokensAsync(await ApiFixture.SignInAsync(laptop, account.Username));
        laptop.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.Token);
        await using var onPhone = await ConnectAsync(phone);
        await using var onLaptop = await ConnectAsync(laptop);

        await phone.PostAsync("/api/account/logout", null).ShouldSucceedAsync();
        await api.Services.GetRequiredService<SessionMaintenanceService>().CloseEndedConnectionsAsync(default);

        await UntilAsync(() => onPhone.State == HubConnectionState.Disconnected);
        Assert.Equal(HubConnectionState.Connected, onLaptop.State);
        await Assert.ThrowsAsync<HttpRequestException>(() => ConnectAsync(phone));
    }

    [Fact]
    public async Task Maintenance_deletes_only_expired_sessions()
    {
        var (client, account) = await api.LoginAsync();
        await api.WithDbAsync(db =>
        {
            db.Sessions.Add(new Session
            {
                AccountId = account.Id, TokenHash = Guid.NewGuid().ToString("N"), ExpiresAt = DateTime.UtcNow.AddMinutes(-1)
            });
            return db.SaveChangesAsync();
        });

        await api.Services.GetRequiredService<SessionMaintenanceService>().DeleteExpiredSessionsAsync(default);

        await api.WithDbAsync(async db => Assert.Equal(1, await db.Sessions.CountAsync(x => x.AccountId == account.Id)));
        await client.GetAsync("/api/account/get-profile").ShouldSucceedAsync(System.Net.HttpStatusCode.OK);
    }

    /// <summary>The names of the events received, in order; only those about one user if given.</summary>
    private static ConcurrentQueue<string> Record(HubConnection hub, string username, params string[] events)
    {
        var received = new ConcurrentQueue<string>();
        foreach (var name in events)
            hub.On<JsonElement>(name, e =>
            {
                if (username == null || e.GetProperty("username").GetString() == username) received.Enqueue(name);
            });
        return received;
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++) await Task.Delay(100);
        Assert.True(condition(), "Nothing happened within 10 seconds.");
    }

    private async Task<HubConnection> ConnectAsync(HttpClient client)
    {
        var hub = new HubConnectionBuilder()
            .WithUrl(new Uri(client.BaseAddress!, WebAPI.Startup.HubPath), options =>
            {
                options.Transports = HttpTransportType.LongPolling; // the in-memory test server has no sockets
                options.HttpMessageHandlerFactory = _ => api.Server.CreateHandler();
                options.AccessTokenProvider =
                    () => Task.FromResult(client.DefaultRequestHeaders.Authorization!.Parameter);
            }).Build();
        await hub.StartAsync();
        return hub;
    }
}
