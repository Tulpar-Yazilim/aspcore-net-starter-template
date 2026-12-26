using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Tests;

public class TelemetryTests(ApiFixture api)
{
    [Fact]
    public async Task Requests_and_queries_reach_the_collector_without_secrets()
    {
        var received = new ConcurrentQueue<(string Path, string Body)>();
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var collector = builder.Build();
        collector.MapPost("/v1/{signal}", async (HttpRequest request) =>
        {
            using var body = new MemoryStream();
            await request.Body.CopyToAsync(body);
            received.Enqueue((request.Path, Encoding.UTF8.GetString(body.ToArray()))); // texts in protobuf are readable
        });
        await collector.StartAsync();

        await using (var traced = api.WithWebHostBuilder(host => host.ConfigureAppConfiguration(config =>
                         config.AddInMemoryCollection(new Dictionary<string, string>
                         {
                             ["OTEL_EXPORTER_OTLP_ENDPOINT"] = collector.Urls.Single(),
                             ["OTEL_EXPORTER_OTLP_PROTOCOL"] = "http/protobuf"
                         }))))
        {
            var client = traced.CreateClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");
            await client.PostAsJsonAsync("/api/account/login?token=query-secret",
                new { username = "traced-user", password = "Body!Secret1", deviceId = "d" });
            await client.GetAsync("/ready");
            using var outgoing = new HttpClient();
            await Assert.ThrowsAsync<HttpRequestException>(() => // nothing listens there; the attempt is traced too
                outgoing.GetAsync("http://127.0.0.1:9/products/p/tokens/purchase-secret"));
        } // disposing sends what is waiting

        var traces = string.Concat(received.Where(x => x.Path == "/v1/traces").Select(x => x.Body));
        Assert.Contains("api/Account/login", traces, System.StringComparison.OrdinalIgnoreCase);
        Assert.Contains("FROM \"Accounts\"", traces);
        Assert.Contains("/products/p/tokens/REDACTED", traces);
        Assert.DoesNotMatch("/ready(?!z)", traces); // /readyz: a container of another test, which is traced here too
        Assert.Contains(received, x => x.Path == "/v1/metrics");
        Assert.All(received, x =>
        {
            Assert.DoesNotContain("query-secret", x.Body);
            Assert.DoesNotContain("purchase-secret", x.Body);
            Assert.DoesNotContain("Body!Secret1", x.Body);
            Assert.DoesNotContain("traced-user", x.Body);
        });
    }
}
