using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

namespace Tests;

internal static class Assertions
{
    /// <summary>Checks the status, the code and the parts every error body has. Returns the body.</summary>
    public static async Task<JsonElement> ShouldFailAsync(this Task<HttpResponseMessage> request,
        HttpStatusCode status, string code)
    {
        var response = await request;
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"Expected {status}, got {response.StatusCode}: {text}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = JsonDocument.Parse(text).RootElement;
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.Equal((int)status, body.GetProperty("status").GetInt32());
        Assert.NotEmpty(body.GetProperty("detail").GetString()!);
        Assert.Equal(Assert.Single(response.Headers.GetValues("X-Correlation-Id")),
            body.GetProperty("correlationId").GetString());
        return body;
    }

    public static async Task ShouldSucceedAsync(this Task<HttpResponseMessage> request,
        HttpStatusCode status = HttpStatusCode.NoContent)
    {
        var response = await request;
        Assert.True(response.StatusCode == status,
            $"Expected {status}, got {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }
}
