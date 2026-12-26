using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Threading.Tasks;
using Core.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Tests;

/// <summary>Whatever goes wrong, the client gets the same shape and no internals.</summary>
public class ErrorTests(ApiFixture api)
{
    [Fact]
    public async Task Validation_errors_name_the_field_and_code()
    {
        var body = await api.NewClient().PostAsJsonAsync("/api/account/register", AccountApiTests.Registration(""))
            .ShouldFailAsync(HttpStatusCode.BadRequest, "ValidationFailed");

        var error = body.GetProperty("errors").GetProperty("username")[0];
        Assert.Equal("UsernameEmpty", error.GetProperty("code").GetString());
        Assert.Equal("Username empty", error.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData("{ broken")]
    [InlineData("")]
    [InlineData("""{"accountId":"not-a-guid"}""")]
    public async Task Unreadable_json_does_not_echo_the_parser(string json)
    {
        var (admin, _) = await api.LoginAsync(AccountType.Admin);
        var body = await admin.PostAsync("/api/account/set-permissions",
                new StringContent(json, Encoding.UTF8, "application/json"))
            .ShouldFailAsync(HttpStatusCode.BadRequest, "MalformedRequest");

        Assert.DoesNotContain("System.", body.ToString());
        Assert.DoesNotContain("LineNumber", body.ToString());
        Assert.Equal(json.Contains("accountId"), body.GetProperty("errors").TryGetProperty("accountId", out _));
    }

    [Fact]
    public async Task Framework_errors_have_the_same_shape()
    {
        var client = api.NewClient();

        await client.GetAsync("/nowhere").ShouldFailAsync(HttpStatusCode.NotFound, "NotFound");
        await client.GetAsync("/api/account/login").ShouldFailAsync(HttpStatusCode.MethodNotAllowed, "MethodNotAllowed");
        await client.PostAsync("/api/account/login", new StringContent("x"))
            .ShouldFailAsync(HttpStatusCode.UnsupportedMediaType, "UnsupportedMediaType");
        client.DefaultRequestHeaders.UserAgent.Clear();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("curl/8.0");
        await client.GetAsync("/api/account/login").ShouldFailAsync(HttpStatusCode.Forbidden, "Forbidden");
    }

    [Fact]
    public async Task Login_is_rate_limited()
    {
        var client = api.NewClient();
        for (var i = 0; i < 10; i++) await client.PostAsJsonAsync("/api/account/login", new { });

        var limited = client.PostAsJsonAsync("/api/account/login", new { });

        await limited.ShouldFailAsync(HttpStatusCode.TooManyRequests, "TooManyRequests");
        Assert.Equal("60", (await limited).Headers.RetryAfter?.ToString());
    }

    [Fact]
    public async Task Unexpected_errors_are_generic()
    {
        var body = await api.NewClient().GetAsync("/api/failure")
            .ShouldFailAsync(HttpStatusCode.InternalServerError, "InternalServerError");

        Assert.DoesNotContain(FailureController.Secret, body.ToString());
    }

    [Theory]
    [InlineData("abc-123", true)]
    [InlineData("a b", false)]
    [InlineData("a%0Ab", false)]
    public async Task Correlation_id_is_kept_only_when_safe(string sent, bool kept)
    {
        var client = api.NewClient();
        client.DefaultRequestHeaders.Add("X-Correlation-Id", sent);

        var body = await client.GetAsync("/nowhere").ShouldFailAsync(HttpStatusCode.NotFound, "NotFound");

        Assert.Equal(kept, body.GetProperty("correlationId").GetString() == sent);
    }

    [Fact]
    public async Task Texts_follow_the_language_and_change_at_once()
    {
        var (admin, _) = await api.LoginAsync(AccountType.Admin);
        var client = api.NewClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("de-DE,de;q=0.9");
        async Task<string> Text() => (await client.GetAsync("/nowhere")
            .ShouldFailAsync(HttpStatusCode.NotFound, "NotFound")).GetProperty("detail").GetString();

        Assert.Equal("Not found", await Text());
        var created = await (await admin.PostAsJsonAsync("/api/translates/add",
                new { languageCode = "de", code = "NotFound", value = "Nicht gefunden" }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<System.Guid>();
        Assert.Equal("Nicht gefunden", await Text());
        await admin.DeleteAsync($"/api/translates/{created}").ShouldSucceedAsync();
        Assert.Equal("Not found", await Text());
    }

    [Fact]
    public async Task Health_endpoints_need_no_browser_user_agent()
    {
        var client = api.CreateClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("curl/8.0");

        await client.GetAsync("/live").ShouldSucceedAsync(HttpStatusCode.OK);
        await client.GetAsync("/ready").ShouldSucceedAsync(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("/firebase-config.json")]
    [InlineData("/google-services.json")]
    [InlineData("/credentials/firebase-config.json")]
    public Task Service_account_keys_are_not_downloadable(string path) =>
        api.NewClient().GetAsync(path).ShouldFailAsync(HttpStatusCode.NotFound, "NotFound");
}

/// <summary>Added to the API by ApiFixture.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/failure")]
public class FailureController : ControllerBase
{
    public const string Secret = "connection string";

    [HttpGet]
    public void Fail() => throw new System.InvalidOperationException(Secret);
}
