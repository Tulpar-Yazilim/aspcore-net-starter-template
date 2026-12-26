using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Business.Security;
using Core.Entities.Concrete;
using Core.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OtpNet;
using Xunit;

namespace Tests;

public class AccountRecoveryTests(ApiFixture api)
{
    private const string NewPassword = "N3w!Password9";

    [Fact]
    public async Task Forgotten_password_is_replaced_by_mail_once()
    {
        var (client, account, email) = await WithEmailAsync();
        for (var i = 0; i < CredentialService.MaxFailedAttempts; i++) // locked out, the usual reason to come here
            await ApiFixture.SignInAsync(api.NewClient(), account.Username, "Wrong!Pass123");

        await PostAsync("forgot-password", new { email = email.ToUpperInvariant() }).ShouldSucceedAsync();
        var token = await api.Mails.TokenAsync(email, 2); // the first one confirmed the address

        await ResetAsync(token, "weak").ShouldFailAsync(HttpStatusCode.BadRequest, "ValidationFailed");
        await ResetAsync(token).ShouldSucceedAsync();
        await ResetAsync(token, "An0ther!Password").ShouldFailAsync(HttpStatusCode.BadRequest, "LinkInvalid");

        await client.GetAsync("/api/account/get-profile").ShouldFailAsync(HttpStatusCode.Unauthorized, "Unauthorized");
        await ApiFixture.SignInAsync(api.NewClient(), account.Username)
            .ShouldFailAsync(HttpStatusCode.Unauthorized, "InvalidCredentials");
        await ApiFixture.SignInAsync(api.NewClient(), account.Username, NewPassword)
            .ShouldSucceedAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Forgot_password_reveals_nothing_and_does_not_flood_the_mailbox()
    {
        var (_, _, email) = await WithEmailAsync();
        await PostAsync("forgot-password", new { email = "nobody@test.io" }).ShouldSucceedAsync();

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ =>
            PostAsync("forgot-password", new { email }).ShouldSucceedAsync()));
        await api.Mails.TokenAsync(email, 2);

        // The queue works in order: once this later mail is there, the earlier requests are done.
        var (_, _, later) = await WithEmailAsync();
        Assert.Single(api.Mails.To(later));
        Assert.Equal(2, api.Mails.To(email).Length);
        Assert.Empty(api.Mails.To("nobody@test.io"));
    }

    [Fact]
    public async Task A_link_dies_with_the_password_or_account_it_was_made_for()
    {
        var (client, account, email) = await WithEmailAsync();
        await PostAsync("forgot-password", new { email }).ShouldSucceedAsync();
        var token = await api.Mails.TokenAsync(email, 2);

        await SetStatusAsync(account.Id, AccountStatus.Inactive);
        await ResetAsync(token).ShouldFailAsync(HttpStatusCode.BadRequest, "LinkInvalid");
        await SetStatusAsync(account.Id, AccountStatus.Active);

        await client.PostAsJsonAsync("/api/account/change-password", new
        {
            currentPassword = ApiFixture.Password, newPassword = NewPassword, confirmNewPassword = NewPassword
        }).ShouldSucceedAsync();
        await ResetAsync(token).ShouldFailAsync(HttpStatusCode.BadRequest, "LinkInvalid");
    }

    [Fact]
    public async Task One_kind_of_token_is_not_another()
    {
        var (client, account, email) = await WithEmailAsync();
        await ChangeEmailAsync(client, $"new-{email}").ShouldSucceedAsync();
        var confirm = await api.Mails.TokenAsync($"new-{email}");
        var access = client.DefaultRequestHeaders.Authorization!.Parameter;

        foreach (var token in new[] { confirm, access, "nonsense", confirm[..^2] + "xx" })
            await ResetAsync(token).ShouldFailAsync(HttpStatusCode.BadRequest, "LinkInvalid");

        var stranger = api.NewClient();
        stranger.DefaultRequestHeaders.Authorization = new("Bearer", confirm);
        await stranger.GetAsync("/api/account/get-profile")
            .ShouldFailAsync(HttpStatusCode.Unauthorized, "Unauthorized");
        await ApiFixture.SignInAsync(api.NewClient(), account.Username).ShouldSucceedAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task An_address_counts_only_after_its_owner_confirmed_it()
    {
        var (client, _) = await api.LoginAsync();
        var email = NewEmail();

        await client.PostAsJsonAsync("/api/account/change-email", new { email, password = "Wrong!Pass123" })
            .ShouldFailAsync(HttpStatusCode.BadRequest, "PasswordError");
        await ChangeEmailAsync(client, "Jo <jo@test.io>").ShouldFailAsync(HttpStatusCode.BadRequest, "ValidationFailed");
        await ChangeEmailAsync(client, email).ShouldSucceedAsync();
        var token = await api.Mails.TokenAsync(email);
        Assert.Null(await EmailOfAsync(client));

        await PostAsync("confirm-email", new { token }).ShouldSucceedAsync();
        Assert.Equal(email, await EmailOfAsync(client));
        await PostAsync("confirm-email", new { token }).ShouldFailAsync(HttpStatusCode.BadRequest, "LinkInvalid");
    }

    [Fact]
    public async Task An_address_belongs_to_one_account_until_that_is_deleted()
    {
        var (first, account) = await api.LoginAsync();
        var (second, _) = await api.LoginAsync();
        var email = NewEmail();
        await api.WithDbAsync(db => db.Accounts.Where(x => x.Id == account.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.Email, email)));
        await ChangeEmailAsync(second, email.ToUpperInvariant()).ShouldSucceedAsync(); // says nothing to the caller yet
        var token = await api.Mails.TokenAsync(email.ToUpperInvariant());

        await PostAsync("confirm-email", new { token }).ShouldFailAsync(HttpStatusCode.Conflict, "EmailAlreadyUsed");
        await first.PostAsJsonAsync("/api/account/delete-profile", new { password = ApiFixture.Password })
            .ShouldSucceedAsync();
        await PostAsync("confirm-email", new { token }).ShouldSucceedAsync();
    }

    [Fact]
    public async Task Registration_can_start_with_an_address()
    {
        var email = NewEmail();
        var body = new
        {
            username = $"reg-{Guid.NewGuid():N}", email, password = ApiFixture.Password,
            confirmPassword = ApiFixture.Password, deviceId = "d", publicKey = "k"
        };
        await PostAsync("register", body).ShouldSucceedAsync(HttpStatusCode.OK);

        await PostAsync("confirm-email", new { token = await api.Mails.TokenAsync(email) }).ShouldSucceedAsync();
        await api.WithDbAsync(async db => Assert.True(await db.Accounts.AnyAsync(x => x.Email == email)));
    }

    [Fact]
    public async Task An_address_gets_a_few_confirmations_but_no_flood()
    {
        var email = NewEmail();
        var (stranger, _) = await api.LoginAsync();
        await ChangeEmailAsync(stranger, email).ShouldSucceedAsync();
        await ChangeEmailAsync(stranger, email).ShouldSucceedAsync(); // too soon: no second mail

        var (owner, _) = await api.LoginAsync();
        await ChangeEmailAsync(owner, email).ShouldSucceedAsync();
        var token = await api.Mails.TokenAsync(email, 2); // the stranger did not use up the owner's
        await PostAsync("confirm-email", new { token }).ShouldSucceedAsync();
        Assert.Equal(email, await EmailOfAsync(owner));

        for (var i = 0; i < AccountLinkService.ConfirmationsPerHour; i++)
            await ChangeEmailAsync((await api.LoginAsync()).Client, email).ShouldSucceedAsync();
        await WithEmailAsync(); // the queue works in order, so the requests above are done after this
        Assert.Equal(AccountLinkService.ConfirmationsPerHour, api.Mails.To(email).Length);
    }

    [Fact]
    public async Task One_account_cannot_use_up_the_confirmations_of_an_address()
    {
        var (stranger, account) = await api.LoginAsync();
        var email = NewEmail();
        var cache = api.Services.GetRequiredService<HybridCache>();
        var address = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email)));
        for (var i = 0; i < AccountLinkService.ConfirmationsPerHour; i++)
        {
            await ChangeEmailAsync(stranger, email).ShouldSucceedAsync();
            await WithEmailAsync(); // the queue works in order, so the request above is done after this
            await cache.RemoveAsync($"mail:confirm-email:{account.Id}:{address}"); // a minute later
        }

        Assert.Equal(3, api.Mails.To(email).Length);
        await ChangeEmailAsync((await api.LoginAsync()).Client, email).ShouldSucceedAsync();
        await api.Mails.TokenAsync(email, 4);
    }

    [Fact]
    public async Task A_mailbox_does_not_buy_more_guesses_at_the_second_factor()
    {
        var (client, account, email) = await WithEmailAsync();
        var codes = await EnableTwoFactorAsync(client);
        for (var i = 0; i < CredentialService.MaxFailedAttempts; i++)
            await ApiFixture.SignInAsync(api.NewClient(), account.Username, code: "000000");

        await PostAsync("forgot-password", new { email }).ShouldSucceedAsync();
        await ResetAsync(await api.Mails.TokenAsync(email, 2)).ShouldSucceedAsync();

        await ApiFixture.SignInAsync(api.NewClient(), account.Username, NewPassword, codes[0])
            .ShouldFailAsync(HttpStatusCode.Unauthorized, "InvalidCredentials");
    }

    [Fact]
    public async Task Without_a_mail_server_nothing_is_promised()
    {
        await using var bare = api.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration(config =>
            config.AddInMemoryCollection(new Dictionary<string, string> { ["EmailConfiguration:SmtpServer"] = "" })));
        var client = bare.CreateClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");

        await client.PostAsJsonAsync("/api/account/forgot-password", new { email = "a@test.io" })
            .ShouldFailAsync(HttpStatusCode.ServiceUnavailable, "MailNotConfigured");
    }

    [Fact]
    public async Task Mail_texts_come_from_the_translations()
    {
        var (_, account, email) = await WithEmailAsync();
        await api.WithDbAsync(async db =>
        {
            db.Translates.Add(new Translate { Language = "nl", Code = "PasswordResetMailSubject", Value = "Wachtwoord" });
            await db.SaveChangesAsync();
            await db.Accounts.Where(x => x.Id == account.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.Language, "nl"));
        });

        await PostAsync("forgot-password", new { email }).ShouldSucceedAsync();
        await api.Mails.TokenAsync(email, 2);

        var mail = api.Mails.To(email)[^1];
        Assert.Equal("Wachtwoord", mail.Subject);
        Assert.Contains($"Hello {account.Username}", mail.Content); // no translation: the built-in text
        Assert.Contains("http://localhost:3000/reset-password?token=", mail.Content);
    }

    [Fact]
    public async Task Recovery_codes_replace_a_lost_authenticator_once_each()
    {
        var (client, account, email) = await WithEmailAsync();
        var codes = await EnableTwoFactorAsync(client);
        Assert.Equal(CredentialService.RecoveryCodeCount, codes.Distinct().Count());
        await api.WithDbAsync(async db =>
            Assert.DoesNotContain(codes[0], (await db.Accounts.SingleAsync(x => x.Id == account.Id)).RecoveryCodes));

        // Resetting the password by mail does not get past the second factor.
        await PostAsync("forgot-password", new { email }).ShouldSucceedAsync();
        await ResetAsync(await api.Mails.TokenAsync(email, 2)).ShouldSucceedAsync();
        await SignInAsync(null).ShouldFailAsync(HttpStatusCode.Unauthorized, "TwoFactorVerifyRequired");

        await SignInAsync("AAAA-AAAA-AAAA-AAAA").ShouldFailAsync(HttpStatusCode.Unauthorized, "OtpCodeInvalid");
        await SignInAsync(codes[0].ToLowerInvariant().Replace("-", " ")).ShouldSucceedAsync(HttpStatusCode.OK);
        await SignInAsync(codes[0]).ShouldFailAsync(HttpStatusCode.Unauthorized, "OtpCodeInvalid");

        var atOnce = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => SignInAsync(codes[1])));
        Assert.Single(atOnce, x => x.StatusCode == HttpStatusCode.OK);

        Task<HttpResponseMessage> SignInAsync(string code) =>
            ApiFixture.SignInAsync(api.NewClient(), account.Username, NewPassword, code);
    }

    [Fact]
    public async Task Turning_two_factor_off_needs_password_and_code()
    {
        var (client, account) = await api.LoginAsync();
        await DisableAsync(ApiFixture.Password, "123456").ShouldFailAsync(HttpStatusCode.Conflict, "TwoFactorNotSetup");
        var codes = await EnableTwoFactorAsync(client);

        await DisableAsync("Wrong!Pass123", codes[0]).ShouldFailAsync(HttpStatusCode.BadRequest, "PasswordError");
        await DisableAsync(ApiFixture.Password, "000000").ShouldFailAsync(HttpStatusCode.BadRequest, "OtpCodeInvalid");
        await DisableAsync(ApiFixture.Password, codes[0]).ShouldSucceedAsync();

        await ApiFixture.SignInAsync(api.NewClient(), account.Username).ShouldSucceedAsync(HttpStatusCode.OK);
        await api.WithDbAsync(async db =>
        {
            var stored = await db.Accounts.SingleAsync(x => x.Id == account.Id);
            Assert.Empty(stored.RecoveryCodes);
            Assert.Null(stored.TwoFactorSecretKey);
        });

        Task<HttpResponseMessage> DisableAsync(string password, string code) =>
            client.PostAsJsonAsync("/api/account/disable-two-factor", new { password, code });
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@test.io";

    private Task<HttpResponseMessage> PostAsync(string action, object body) =>
        api.NewClient().PostAsJsonAsync($"/api/account/{action}", body);

    private Task<HttpResponseMessage> ResetAsync(string token, string password = NewPassword) =>
        PostAsync("reset-forgotten-password", new { token, password, confirmPassword = password });

    private static Task<HttpResponseMessage> ChangeEmailAsync(HttpClient client, string email) =>
        client.PostAsJsonAsync("/api/account/change-email", new { email, password = ApiFixture.Password });

    private static async Task<string> EmailOfAsync(HttpClient client)
    {
        var profile = await client.GetFromJsonAsync<JsonElement>("/api/account/get-profile");
        return profile.TryGetProperty("email", out var email) ? email.GetString() : null;
    }

    private Task SetStatusAsync(Guid id, AccountStatus status) => api.WithDbAsync(db => db.Accounts
        .Where(x => x.Id == id).ExecuteUpdateAsync(set => set.SetProperty(x => x.AccountStatus, status)));

    /// <summary>A signed-in account with a confirmed address; one mail has been sent to it.</summary>
    private async Task<(HttpClient Client, Account Account, string Email)> WithEmailAsync()
    {
        var (client, account) = await api.LoginAsync();
        var email = NewEmail();
        await ChangeEmailAsync(client, email).ShouldSucceedAsync();
        await PostAsync("confirm-email", new { token = await api.Mails.TokenAsync(email) }).ShouldSucceedAsync();
        return (client, account, email);
    }

    private static async Task<string[]> EnableTwoFactorAsync(HttpClient client)
    {
        var setup = await (await client.PostAsJsonAsync("/api/account/setup-two-factor",
            new { password = ApiFixture.Password })).Content.ReadFromJsonAsync<JsonElement>();
        var totp = new Totp(Base32Encoding.ToBytes(setup.GetProperty("secretKey").GetString()));
        var result = await (await client.PostAsJsonAsync("/api/account/verify-two-factor",
            new { code = totp.ComputeTotp() })).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>();
        return result.GetProperty("recoveryCodes").EnumerateArray().Select(x => x.GetString()).ToArray();
    }
}
