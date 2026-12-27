using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using Business.Security;
using Core.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using OtpNet;
using Xunit;

namespace Tests;

/// <summary>What an attacker leaves behind, and what a stolen database or a curious visitor does not get.</summary>
public class HardeningTests(ApiFixture api)
{
    [Fact]
    public async Task Attacks_on_an_account_are_logged_with_its_id_and_the_address()
    {
        var (_, account) = await api.LoginAsync();
        var client = api.NewClient();
        for (var i = 0; i <= CredentialService.MaxFailedAttempts; i++)
            await ApiFixture.SignInAsync(client, account.Username, "Wrong!Pass123")
                .ShouldFailAsync(HttpStatusCode.Unauthorized, "InvalidCredentials");

        var events = api.SecurityEvents.Of(account.Id);
        Assert.Equal(
        [
            "CredentialsRejected", "CredentialsRejected", "CredentialsRejected", "CredentialsRejected",
            "AccountLocked", "CredentialsRejected"
        ], events.ConvertAll(x => x.Event));
        Assert.All(events, x => Assert.Equal(ApiFixture.IpOf(client), x.ClientIp));
    }

    [Fact]
    public async Task An_unknown_username_is_logged_without_the_name()
    {
        var client = api.NewClient();
        await ApiFixture.SignInAsync(client, "MyS3cret!Password")
            .ShouldFailAsync(HttpStatusCode.Unauthorized, "InvalidCredentials");

        var entry = Assert.Single(api.SecurityEvents.From(ApiFixture.IpOf(client)));
        Assert.Equal("CredentialsRejected", entry.Event);
        Assert.Null(entry.AccountId);
        Assert.DoesNotContain("MyS3cret", entry.Text);
    }

    [Fact]
    public async Task Reuse_of_a_refresh_token_is_logged()
    {
        var (client, account) = await api.LoginAsync();
        var tokens = await ApiFixture.TokensAsync(await ApiFixture.SignInAsync(client, account.Username));
        var body = new { refreshToken = tokens.RefreshToken };

        await client.PostAsJsonAsync("/api/account/refresh-token", body).ShouldSucceedAsync(HttpStatusCode.OK);
        Assert.Empty(api.SecurityEvents.Of(account.Id));
        await client.PostAsJsonAsync("/api/account/refresh-token", body)
            .ShouldFailAsync(HttpStatusCode.Unauthorized, "RefreshTokenInvalid");
        Assert.Equal("RefreshTokenReused", Assert.Single(api.SecurityEvents.Of(account.Id)).Event);
    }

    [Fact]
    public async Task The_database_does_not_reveal_the_authenticator_secret()
    {
        var (client, account) = await api.LoginAsync();
        var setup = await (await client.PostAsJsonAsync("/api/account/setup-two-factor",
            new { password = ApiFixture.Password })).Content.ReadFromJsonAsync<JsonElement>();
        var secret = setup.GetProperty("secretKey").GetString()!;

        await api.WithDbAsync(async db =>
        {
            var stored = (await db.Accounts.SingleAsync(x => x.Id == account.Id)).TwoFactorSecretKey;
            Assert.StartsWith("v1:", stored);
            Assert.DoesNotContain(secret, stored);
        });
        await client.PostAsJsonAsync("/api/account/verify-two-factor",
            new { code = new Totp(Base32Encoding.ToBytes(secret)).ComputeTotp() }).ShouldSucceedAsync(HttpStatusCode.OK);
    }

    [Fact]
    public void Encrypted_secrets_belong_to_one_key_and_one_owner()
    {
        var owner = Guid.NewGuid();
        var protector = Protector("one");
        var stored = protector.Protect("SECRET", owner);

        Assert.Equal("SECRET", protector.Unprotect(stored, owner));
        Assert.NotEqual(stored, protector.Protect("SECRET", owner));
        Assert.ThrowsAny<CryptographicException>(() => protector.Unprotect(stored, Guid.NewGuid()));
        Assert.ThrowsAny<CryptographicException>(() => Protector("two").Unprotect(stored, owner));
        Assert.Equal("JBSWY3DPEHPK3PXP", protector.Unprotect("JBSWY3DPEHPK3PXP", owner)); // from before encryption

        static SecretProtector Protector(string key) => new(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string> { ["Encryption:Key"] = key }).Build());
    }

    [Fact]
    public async Task Production_hides_the_api_document_and_insists_on_https()
    {
        await using var production = api.WithWebHostBuilder(builder => builder.UseEnvironment("Production")
            .ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string>
            {
                ["TokenOptions:SecurityKey"] = "0123456789abcdef0123456789abcdef",
                ["Encryption:Key"] = "fedcba9876543210fedcba9876543210"
            })));
        var client = production.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://api.example.com") // HSTS leaves localhost alone
        });
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");

        foreach (var path in new[] { "/openapi/v1.json", "/scalar", "/scalar/v1" })
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);

        var response = await client.GetAsync("/api/account/get-profile");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.Contains("Strict-Transport-Security"));

        Assert.Equal(HttpStatusCode.OK, (await api.NewClient().GetAsync("/openapi/v1.json")).StatusCode);
    }

    [Theory]
    [InlineData("/api/account/get-profile")]
    [InlineData("/live")]
    [InlineData("/api/failure")] // the exception handler clears earlier headers
    public async Task Every_response_has_the_security_headers(string path)
    {
        var response = await api.NewClient().GetAsync(path);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        Assert.Equal("frame-ancestors 'none'", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
    }

    [Fact]
    public async Task Uploaded_files_keep_their_stricter_policy()
    {
        var name = $"{Guid.NewGuid()}.png";
        Directory.CreateDirectory(api.MediaFolder);
        var file = Path.Combine(api.MediaFolder, name);
        await File.WriteAllBytesAsync(file, [1], TestContext.Current.CancellationToken);
        try
        {
            var response = await api.NewClient().GetAsync($"/media/{name}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
            Assert.Equal("default-src 'none'; sandbox",
                Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
        }
        finally
        {
            File.Delete(file);
        }
    }
}
