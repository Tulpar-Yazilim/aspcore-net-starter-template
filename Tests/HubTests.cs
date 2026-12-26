using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace Tests;

public class HubTests(ApiFixture api)
{
    [Fact]
    public async Task Others_see_a_user_come_online_and_an_ended_session_cannot_connect()
    {
        var (first, _) = await api.LoginAsync();
        var (second, account) = await api.LoginAsync();
        var online = new TaskCompletionSource<string>();
        await using var listener = Connect(first);
        listener.On<JsonElement>("user_online", e => online.TrySetResult(e.GetProperty("username").GetString()));
        await listener.StartAsync();

        await using (var hub = Connect(second)) await hub.StartAsync();
        Assert.Equal(account.Username,
            await online.Task.WaitAsync(TimeSpan.FromSeconds(10)));

        await second.PostAsync("/api/account/logout", null).ShouldSucceedAsync();
        await using var refused = Connect(second);
        await Assert.ThrowsAsync<HttpRequestException>(() => refused.StartAsync());
    }

    private HubConnection Connect(HttpClient client) => new HubConnectionBuilder()
        .WithUrl(new Uri(client.BaseAddress!, WebAPI.Startup.HubPath), options =>
        {
            options.Transports = HttpTransportType.LongPolling; // the in-memory test server has no sockets
            options.HttpMessageHandlerFactory = _ => api.Server.CreateHandler();
            options.AccessTokenProvider = () => Task.FromResult(client.DefaultRequestHeaders.Authorization!.Parameter);
        }).Build();
}
