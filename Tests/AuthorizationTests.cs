using System;
using System.Linq;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Core.Enums;
using Core.Security;
using Xunit;

namespace Tests;

public class AuthorizationTests(ApiFixture api)
{
    private const string Translates = "/api/translates/languages/en";

    [Fact]
    public async Task Permission_works_and_is_revoked_without_a_new_login()
    {
        var (user, account) = await api.LoginAsync();
        var (admin, _) = await api.LoginAsync(AccountType.Admin);
        Task Grant(params string[] permissions) => admin.PostAsJsonAsync("/api/account/set-permissions",
            new { accountId = account.Id, permissions }).ShouldSucceedAsync();

        // The admin goes first: a result cached for the admin once leaked to the user.
        await admin.GetAsync(Translates).ShouldSucceedAsync(HttpStatusCode.OK);
        await user.GetAsync(Translates).ShouldFailAsync(HttpStatusCode.Forbidden, "Forbidden");
        await Grant(Permissions.TranslatesManage);
        await user.GetAsync(Translates).ShouldSucceedAsync(HttpStatusCode.OK);
        await user.GetAsync("/api/logs").ShouldFailAsync(HttpStatusCode.Forbidden, "Forbidden");
        await Grant();
        await user.GetAsync(Translates).ShouldFailAsync(HttpStatusCode.Forbidden, "Forbidden");
    }

    [Fact]
    public async Task Only_admins_grant_permissions_and_only_known_ones()
    {
        var (user, account) = await api.LoginAsync();
        var (admin, _) = await api.LoginAsync(AccountType.Admin);

        // Invalid on purpose: authorization must answer before validation does.
        await user.PostAsJsonAsync("/api/account/set-permissions", new { accountId = account.Id })
            .ShouldFailAsync(HttpStatusCode.Forbidden, "Forbidden");
        var body = await admin.PostAsJsonAsync("/api/account/set-permissions",
                new { accountId = account.Id, permissions = new[] { "nope" } })
            .ShouldFailAsync(HttpStatusCode.BadRequest, "ValidationFailed");
        Assert.Equal("PermissionUnknown",
            body.GetProperty("errors").GetProperty("permissions[0]")[0].GetProperty("code").GetString());
        await admin.PostAsJsonAsync("/api/account/set-permissions",
                new { accountId = Guid.NewGuid(), permissions = Array.Empty<string>() })
            .ShouldFailAsync(HttpStatusCode.NotFound, "AccountNotFound");
    }

    [Fact]
    public async Task Audit_log_says_who_changed_what_but_no_secrets()
    {
        var (_, account) = await api.LoginAsync();
        var (admin, adminAccount) = await api.LoginAsync(AccountType.Admin);
        admin.DefaultRequestHeaders.Add("X-Correlation-Id", "audit-test");
        await admin.PostAsJsonAsync("/api/account/reset-password", new
        {
            accountId = account.Id, password = "N3w!Password9", confirmPassword = "N3w!Password9"
        }).ShouldSucceedAsync();

        var page = await admin.GetFromJsonAsync<JsonElement>($"/api/logs?entityId={account.Id}&pageSize=1");

        Assert.Equal(2, page.GetProperty("totalCount").GetInt32()); // created, then updated
        var log = page.GetProperty("items").EnumerateArray().Single();
        Assert.Equal("Updated", log.GetProperty("action").GetString());
        Assert.Equal(adminAccount.Id, log.GetProperty("actorId").GetGuid());
        Assert.Equal("audit-test", log.GetProperty("correlationId").GetString());
        var change = Assert.Single(log.GetProperty("changes").EnumerateObject());
        Assert.Equal("Password", change.Name);
        Assert.Equal("[redacted]", change.Value.GetProperty("new").GetString());
        Assert.Equal("[redacted]", change.Value.GetProperty("old").GetString());
    }

    //#if (UsePurchases)
    [Theory]
    [InlineData("validate-apple-receipt")]
    [InlineData("validate-google-receipt")]
    public Task Receipts_need_a_signed_in_user(string action) => api.NewClient()
        .PostAsJsonAsync($"/api/in-app-purchase/{action}", new { })
        .ShouldFailAsync(HttpStatusCode.Unauthorized, "Unauthorized");
    //#endif
}
