using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using Core.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Tests;

public class ApplePurchaseTests
{
    private const string Production = "https://production.test";
    private const string Sandbox = "https://sandbox.test";

    private readonly Dictionary<string, Func<HttpResponseMessage>> _apple = [];
    private readonly List<string> _calls = [];

    [Fact]
    public async Task Apples_answer_counts_and_not_what_the_client_sent()
    {
        _apple[$"{Production}/inApps/v1/transactions/42"] = () => Answer(new
        {
            transactionId = "42", productId = "cheap", bundleId = "io.app", environment = "Production",
            purchaseDate = 1700000000000, quantity = 1
        });

        var purchase = await ValidateAsync(Jws(new
            { transactionId = "42", productId = "expensive", bundleId = "io.app", quantity = 99 }));

        Assert.Equal("cheap", purchase.ProductId);
        Assert.Equal(1, purchase.Quantity);
        Assert.Equal(new DateTime(2023, 11, 14, 22, 13, 20, DateTimeKind.Utc), purchase.PurchaseDate);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Free_sandbox_purchases_count_only_when_allowed(bool allowed)
    {
        _apple[$"{Sandbox}/inApps/v1/transactions/42"] = () => Answer(new
            { transactionId = "42", productId = "p", bundleId = "io.app", environment = "Sandbox", purchaseDate = 1 });

        var purchase = await ValidateAsync(Jws(new { transactionId = "42", environment = "Sandbox" }), allowed);

        Assert.Equal(allowed ? "Sandbox" : null, purchase?.Environment);
        Assert.Equal(allowed ? 2 : 1, _calls.Count);
    }

    [Fact]
    public async Task Refunded_and_foreign_purchases_are_refused()
    {
        _apple[$"{Production}/inApps/v1/transactions/1"] = () => Answer(new
            { transactionId = "1", productId = "p", bundleId = "io.app", purchaseDate = 1, revocationDate = 2 });
        _apple[$"{Production}/inApps/v1/transactions/2"] = () => Answer(new
            { transactionId = "2", productId = "p", bundleId = "other.app", purchaseDate = 1 });

        Assert.Null(await ValidateAsync(Jws(new { transactionId = "1" })));
        Assert.Null(await ValidateAsync(Jws(new { transactionId = "2" })));
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("a.b.c")]
    [InlineData(null)]
    public async Task Unreadable_input_never_reaches_apple(string receipt)
    {
        Assert.Null(await ValidateAsync(receipt));
        Assert.Null(await ValidateAsync(Jws(new { transactionId = "../../other" })));
        Assert.Empty(_calls);
    }

    [Fact]
    public async Task An_outage_is_not_an_invalid_receipt()
    {
        _apple[$"{Production}/inApps/v1/transactions/42"] = () => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        await Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            ValidateAsync(Jws(new { transactionId = "42" })));
    }

    private async Task<AppleInAppPurchase> ValidateAsync(string receipt, bool allowSandbox = false)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
        {
            ["InAppPurchaseSettings:AppleProductionUrl"] = Production,
            ["InAppPurchaseSettings:AppleSandboxUrl"] = Sandbox,
            ["InAppPurchaseSettings:AppleAllowSandbox"] = allowSandbox.ToString(),
            ["InAppPurchaseSettings:AppleBundleId"] = "io.app",
            ["InAppPurchaseSettings:AppleKeyId"] = "key-id",
            ["InAppPurchaseSettings:AppleIssuerId"] = "issuer",
            ["InAppPurchaseSettings:ApplePrivateKey"] = key.ExportPkcs8PrivateKeyPem().Replace("\n", "\\n")
        }).Build();
        return await new ApplePurchaseValidator(new HttpClient(new Apple(this, key)), configuration,
            NullLogger<ApplePurchaseValidator>.Instance).ValidateAsync(receipt, default);
    }

    private static string Jws(object payload) =>
        $"e30.{Base64UrlEncoder.Encode(JsonSerializer.SerializeToUtf8Bytes(payload))}.c2ln";

    private static HttpResponseMessage Answer(object transaction) =>
        new() { Content = JsonContent.Create(new { signedTransactionInfo = Jws(transaction) }) };

    /// <summary>Checks our signature like Apple does, then answers from the table; 404 otherwise.</summary>
    private sealed class Apple(ApplePurchaseTests test, ECDsa key) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var url = request.RequestUri!.ToString();
            test._calls.Add(url);
            var jwt = request.Headers.Authorization!.Parameter!.Split('.');
            Assert.Contains("\"kid\":\"key-id\"", Base64UrlEncoder.Decode(jwt[0]));
            Assert.True(key.VerifyData(System.Text.Encoding.ASCII.GetBytes($"{jwt[0]}.{jwt[1]}"),
                Base64UrlEncoder.DecodeBytes(jwt[2]), HashAlgorithmName.SHA256));
            return Task.FromResult(test._apple.TryGetValue(url, out var answer)
                ? answer()
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
