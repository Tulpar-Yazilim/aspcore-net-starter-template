using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Business.Security;
using Core.Enums;
using Microsoft.EntityFrameworkCore;
using OtpNet;
using Xunit;

namespace Tests;

public class AuthenticationTests(ApiFixture api)
{
    private const string Profile = "/api/account/get-profile";

    [Fact]
    public async Task Profile_needs_a_valid_token()
    {
        var client = api.NewClient();
        await client.GetAsync(Profile).ShouldFailAsync(HttpStatusCode.Unauthorized, "Unauthorized");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-token");
        await client.GetAsync(Profile).ShouldFailAsync(HttpStatusCode.Unauthorized, "Unauthorized");
    }

    [Fact]
    public async Task Unknown_user_and_wrong_password_are_indistinguishable()
    {
        var (_, account) = await api.LoginAsync();

        foreach (var username in new[] { account.Username, "nobody" })
            await ApiFixture.SignInAsync(api.NewClient(), username, "Wrong!Pass123")
                .ShouldFailAsync(HttpStatusCode.Unauthorized, "InvalidCredentials");
    }

    [Fact]
    public async Task Repeated_failures_lock_the_account_for_a_while()
    {
        var (_, account) = await api.LoginAsync();
        for (var i = 0; i < CredentialService.MaxFailedAttempts; i++)
            await ApiFixture.SignInAsync(api.NewClient(), account.Username, "Wrong!Pass123")
                .ShouldFailAsync(HttpStatusCode.Unauthorized, "InvalidCredentials");

        await ApiFixture.SignInAsync(api.NewClient(), account.Username)
            .ShouldFailAsync(HttpStatusCode.Unauthorized, "InvalidCredentials");

        await api.WithDbAsync(db => db.Accounts.Where(x => x.Id == account.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.LockedUntil, DateTime.UtcNow.AddSeconds(-1))));
        await ApiFixture.SignInAsync(api.NewClient(), account.Username).ShouldSucceedAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Refresh_rotates_the_token_and_reuse_ends_the_session()
    {
        var (_, account) = await api.LoginAsync();
        var client = api.NewClient();
        var first = await ApiFixture.TokensAsync(await ApiFixture.SignInAsync(client, account.Username));
        var second = await ApiFixture.TokensAsync(await RefreshAsync(first.RefreshToken));

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", second.Token);
        await client.GetAsync(Profile).ShouldSucceedAsync(HttpStatusCode.OK);

        await RefreshAsync(first.RefreshToken).ShouldFailAsync(HttpStatusCode.Unauthorized, "RefreshTokenInvalid");

        await RefreshAsync(second.RefreshToken).ShouldFailAsync(HttpStatusCode.Unauthorized, "RefreshTokenInvalid");
        await client.GetAsync(Profile).ShouldFailAsync(HttpStatusCode.Unauthorized, "Unauthorized");
    }

    [Fact]
    public async Task Refresh_token_is_not_stored_in_plain_text()
    {
        var (_, account) = await api.LoginAsync();
        var tokens = await ApiFixture.TokensAsync(await ApiFixture.SignInAsync(api.NewClient(), account.Username));

        await api.WithDbAsync(async db =>
            Assert.False(await db.Sessions.AnyAsync(x => x.TokenHash == tokens.RefreshToken)));
    }

    [Fact]
    public async Task Inactive_account_is_signed_out_at_once_and_cannot_refresh()
    {
        var (client, account) = await api.LoginAsync();
        var tokens = await ApiFixture.TokensAsync(await ApiFixture.SignInAsync(client, account.Username));

        await api.WithDbAsync(db => db.Accounts.Where(x => x.Id == account.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.AccountStatus, AccountStatus.Inactive)));

        await client.GetAsync(Profile).ShouldFailAsync(HttpStatusCode.Unauthorized, "Unauthorized");
        await RefreshAsync(tokens.RefreshToken).ShouldFailAsync(HttpStatusCode.Unauthorized, "RefreshTokenInvalid");
    }

    [Fact]
    public async Task Logout_ends_only_this_session()
    {
        var (phone, account) = await api.LoginAsync();
        var laptop = await SecondSessionAsync(account.Username);

        await phone.PostAsync("/api/account/logout", null).ShouldSucceedAsync();

        await phone.GetAsync(Profile).ShouldFailAsync(HttpStatusCode.Unauthorized, "Unauthorized");
        await laptop.GetAsync(Profile).ShouldSucceedAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Changing_the_password_ends_the_other_sessions()
    {
        var (phone, account) = await api.LoginAsync();
        var laptop = await SecondSessionAsync(account.Username);
        const string newPassword = "N3w!Password9";

        await phone.PostAsJsonAsync("/api/account/change-password", new
        {
            currentPassword = "Wrong!Pass123", newPassword, confirmNewPassword = newPassword
        }).ShouldFailAsync(HttpStatusCode.BadRequest, "PasswordError");
        await phone.PostAsJsonAsync("/api/account/change-password", new
        {
            currentPassword = ApiFixture.Password, newPassword, confirmNewPassword = newPassword
        }).ShouldSucceedAsync();

        await phone.GetAsync(Profile).ShouldSucceedAsync(HttpStatusCode.OK);
        await laptop.GetAsync(Profile).ShouldFailAsync(HttpStatusCode.Unauthorized, "Unauthorized");
        await ApiFixture.SignInAsync(api.NewClient(), account.Username, newPassword)
            .ShouldSucceedAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Only_an_admin_can_reset_a_password()
    {
        var (user, account) = await api.LoginAsync();
        var (admin, _) = await api.LoginAsync(AccountType.Admin);
        var body = new { accountId = account.Id, password = "N3w!Password9", confirmPassword = "N3w!Password9" };

        await user.PostAsJsonAsync("/api/account/reset-password", body)
            .ShouldFailAsync(HttpStatusCode.Forbidden, "Forbidden");
        await admin.PostAsJsonAsync("/api/account/reset-password", body).ShouldSucceedAsync();

        await user.GetAsync(Profile).ShouldFailAsync(HttpStatusCode.Unauthorized, "Unauthorized");
        await ApiFixture.SignInAsync(api.NewClient(), account.Username, "N3w!Password9")
            .ShouldSucceedAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Two_factor_cannot_be_bypassed()
    {
        var (client, account) = await api.LoginAsync();
        var password = new { password = ApiFixture.Password };

        // Knowing the password alone gets nobody a secret.
        await api.NewClient().PostAsJsonAsync("/api/account/setup-two-factor", password)
            .ShouldFailAsync(HttpStatusCode.Unauthorized, "Unauthorized");

        var setup = await (await client.PostAsJsonAsync("/api/account/setup-two-factor", password))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>();
        var totp = new Totp(Base32Encoding.ToBytes(setup.GetProperty("secretKey").GetString()));

        // Not confirmed yet: a half-finished setup must not lock the owner out.
        await ApiFixture.SignInAsync(api.NewClient(), account.Username).ShouldSucceedAsync(HttpStatusCode.OK);

        await client.PostAsJsonAsync("/api/account/verify-two-factor", new { code = "000000" })
            .ShouldFailAsync(HttpStatusCode.BadRequest, "OtpCodeInvalid");
        await client.PostAsJsonAsync("/api/account/verify-two-factor", new { code = totp.ComputeTotp() })
            .ShouldSucceedAsync(HttpStatusCode.OK);

        await client.PostAsJsonAsync("/api/account/setup-two-factor", password)
            .ShouldFailAsync(HttpStatusCode.Conflict, "TwoFactorAlreadyEnabled");
        await ApiFixture.SignInAsync(api.NewClient(), account.Username)
            .ShouldFailAsync(HttpStatusCode.Unauthorized, "TwoFactorVerifyRequired");

        var next = totp.ComputeTotp(DateTime.UtcNow.AddSeconds(30));
        await ApiFixture.SignInAsync(api.NewClient(), account.Username, code: next)
            .ShouldSucceedAsync(HttpStatusCode.OK);
        await ApiFixture.SignInAsync(api.NewClient(), account.Username, code: next) // seen over the shoulder
            .ShouldFailAsync(HttpStatusCode.Unauthorized, "OtpCodeInvalid");
    }

    private Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        api.NewClient().PostAsJsonAsync("/api/account/refresh-token", new { refreshToken });

    private async Task<HttpClient> SecondSessionAsync(string username)
    {
        var client = api.NewClient();
        var tokens = await ApiFixture.TokensAsync(await ApiFixture.SignInAsync(client, username));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.Token);
        return client;
    }
}
