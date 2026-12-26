using System;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Core.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace Business.Helpers;

public interface IApplePurchaseValidator
{
    /// <summary>
    /// Returns the purchase as Apple reports it, or null if Apple does not know it, it was refunded, or it belongs
    /// to another app. It stays valid on every call: store TransactionId with a unique index before granting anything.
    /// </summary>
    Task<AppleInAppPurchase> ValidateAsync(string signedTransaction, CancellationToken cancellationToken);
}

/// <summary>
/// The transaction sent by the client is only used to find its id. Everything returned comes from Apple's own answer
/// over TLS, so a client cannot change the product, quantity or environment.
/// </summary>
public class ApplePurchaseValidator(
    HttpClient http,
    IConfiguration configuration,
    ILogger<ApplePurchaseValidator> logger) : IApplePurchaseValidator
{
    private readonly IConfigurationSection _settings = configuration.GetSection("InAppPurchaseSettings");

    public async Task<AppleInAppPurchase> ValidateAsync(string signedTransaction, CancellationToken cancellationToken)
    {
        var transactionId = Text(Payload(signedTransaction), "transactionId");
        // Digits only: the id becomes part of the URL.
        if (string.IsNullOrEmpty(transactionId) || !transactionId.All(char.IsAsciiDigit)) return null;

        // Sandbox purchases are free, so they count only where that is wanted (TestFlight, App Review).
        var answer = await FetchAsync(_settings["AppleProductionUrl"], transactionId, cancellationToken);
        if (answer == null && _settings.GetValue<bool>("AppleAllowSandbox"))
            answer = await FetchAsync(_settings["AppleSandboxUrl"], transactionId, cancellationToken);

        if (Payload(answer) is not { } transaction || Text(transaction, "bundleId") != _settings["AppleBundleId"] ||
            Text(transaction, "transactionId") != transactionId || transaction.TryGetProperty("revocationDate", out _))
            return null;

        return new AppleInAppPurchase
        {
            TransactionId = transactionId,
            OriginalTransactionId = Text(transaction, "originalTransactionId"),
            ProductId = Text(transaction, "productId"),
            PurchaseDate = Date(transaction, "purchaseDate") ?? DateTime.MinValue,
            ExpiresDate = Date(transaction, "expiresDate"),
            Quantity = transaction.TryGetProperty("quantity", out var quantity) ? quantity.GetInt32() : 1,
            Type = Text(transaction, "type"),
            Environment = Text(transaction, "environment"),
            BundleId = Text(transaction, "bundleId"),
            TransactionReason = Text(transaction, "transactionReason")
        };
    }

    /// <summary>Null when Apple does not know the transaction in this environment.</summary>
    private async Task<string> FetchAsync(string baseUrl, string transactionId, CancellationToken cancellationToken)
    {
        using var request =
            new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/inApps/v1/transactions/{transactionId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateApiToken());
        using var response = await http.SendAsync(request, cancellationToken);

        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest) return null;
        if (!response.IsSuccessStatusCode)
        {
            // Our credentials, a rate limit or an outage: not the customer's fault, so not "invalid receipt".
            logger.LogError("App Store API answered {Status}: {Body}", (int)response.StatusCode,
                await response.Content.ReadAsStringAsync(cancellationToken));
            throw new ServiceUnavailableException();
        }

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        return Text(body, "signedTransactionInfo");
    }

    private string CreateApiToken()
    {
        using var key = ECDsa.Create();
        key.ImportFromPem(_settings["ApplePrivateKey"]?.Replace("\\n", "\n"));
        var credentials = new SigningCredentials(new ECDsaSecurityKey(key) { KeyId = _settings["AppleKeyId"] },
            SecurityAlgorithms.EcdsaSha256)
        {
            CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false } // the key is disposed
        };

        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(new JwtHeader(credentials), new JwtPayload
        {
            { "iss", _settings["AppleIssuerId"] },
            { "iat", now },
            { "exp", now + 300 },
            { "aud", "appstoreconnect-v1" },
            { "bid", _settings["AppleBundleId"] }
        }));
    }

    /// <summary>The middle part of a JWS, unverified. Null when it is not one.</summary>
    private static JsonElement? Payload(string jws)
    {
        var parts = jws?.Split('.');
        if (parts is not { Length: 3 }) return null;
        try
        {
            var payload = JsonSerializer.Deserialize<JsonElement>(Base64UrlEncoder.DecodeBytes(parts[1]));
            return payload.ValueKind == JsonValueKind.Object ? payload : null;
        }
        catch (Exception e) when (e is FormatException or JsonException)
        {
            return null;
        }
    }

    private static string Text(JsonElement? json, string name) =>
        json is { } j && j.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static DateTime? Date(JsonElement json, string name) => json.TryGetProperty(name, out var value)
        ? DateTimeOffset.FromUnixTimeMilliseconds(value.GetInt64()).UtcDateTime
        : null;
}

public class AppleInAppPurchase
{
    public string TransactionId { get; set; }
    public string OriginalTransactionId { get; set; }
    public string ProductId { get; set; }
    public DateTime PurchaseDate { get; set; }

    /// <summary>Subscriptions only.</summary>
    public DateTime? ExpiresDate { get; set; }

    public int Quantity { get; set; }
    public string Type { get; set; }

    /// <summary>Production or Sandbox.</summary>
    public string Environment { get; set; }

    public string BundleId { get; set; }
    public string TransactionReason { get; set; }
}
