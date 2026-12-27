using System;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace Business.Security;

/// <summary>
/// Encrypts secrets the API must be able to read again, so a copy of the database is not enough to use them.
/// Its key is not the token key: that one can be replaced at any time, this one only by encrypting everything again.
/// </summary>
public class SecretProtector(IConfiguration configuration)
{
    private const string Prefix = "v1:"; // not possible in base32, so values from before encryption stay readable
    private const int TagSize = 16;
    private static readonly int NonceSize = AesGcm.NonceByteSizes.MaxSize;

    private readonly byte[] _key = HKDF.DeriveKey(HashAlgorithmName.SHA256,
        Encoding.UTF8.GetBytes(configuration["Encryption:Key"] ?? ""), 32, info: "secret-protector"u8.ToArray());

    /// <summary>The result can only be read for the same owner: copied to another row it is worthless.</summary>
    public string Protect(string secret, Guid owner)
    {
        var plain = Encoding.UTF8.GetBytes(secret);
        var result = new byte[NonceSize + TagSize + plain.Length];
        var nonce = result.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plain, result.AsSpan(NonceSize + TagSize), result.AsSpan(NonceSize, TagSize),
            owner.ToByteArray());
        return Prefix + Convert.ToBase64String(result);
    }

    public string Unprotect(string value, Guid owner)
    {
        if (!value.StartsWith(Prefix, StringComparison.Ordinal)) return value;

        var data = Convert.FromBase64String(value[Prefix.Length..]).AsSpan();
        var plain = new byte[data.Length - NonceSize - TagSize];
        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(data[..NonceSize], data[(NonceSize + TagSize)..], data.Slice(NonceSize, TagSize), plain,
            owner.ToByteArray());
        return Encoding.UTF8.GetString(plain);
    }
}
