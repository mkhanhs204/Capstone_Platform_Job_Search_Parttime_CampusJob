using System.Security.Cryptography;
using System.Text;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Infrastructure.Integrations.Ekyc;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Security;

public class CccdSecurityService : ICccdSecurityService
{
    private readonly byte[] _hmacKey;
    private readonly byte[] _aesKey;

    public CccdSecurityService(IOptions<EkycSettings> ekycOptions)
    {
        var settings = ekycOptions.Value;

        var rawHmacSecret = !string.IsNullOrWhiteSpace(settings.HashSecretKey)
            ? settings.HashSecretKey
            : "your-ekyc-hash-secret-key";
        _hmacKey = SHA256.HashData(Encoding.UTF8.GetBytes(rawHmacSecret));

        var rawAesSecret = !string.IsNullOrWhiteSpace(settings.EncryptionKey)
            ? settings.EncryptionKey
            : "your-ekyc-encryption-key";
        _aesKey = SHA256.HashData(Encoding.UTF8.GetBytes(rawAesSecret)); // 32 bytes (256-bit key)
    }

    public string ComputeHash(string rawCccd)
    {
        if (string.IsNullOrWhiteSpace(rawCccd))
            throw new ArgumentException("CCCD cannot be empty.", nameof(rawCccd));

        var normalized = rawCccd.Trim();
        using var hmac = new HMACSHA256(_hmacKey);
        var hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    public string Mask(string rawCccd)
    {
        if (string.IsNullOrWhiteSpace(rawCccd))
            return "************";

        var cleaned = rawCccd.Trim();
        if (cleaned.Length != 12)
            return "********";

        return $"{cleaned[..3]}*****{cleaned[^4..]}";
    }

    public string Encrypt(string rawCccd)
    {
        if (string.IsNullOrWhiteSpace(rawCccd))
            throw new ArgumentException("CCCD cannot be empty.", nameof(rawCccd));

        var plaintextBytes = Encoding.UTF8.GetBytes(rawCccd.Trim());
        var nonce = RandomNumberGenerator.GetBytes(12); // 96-bit nonce for AES-GCM
        var tag = new byte[16]; // 128-bit authentication tag
        var ciphertext = new byte[plaintextBytes.Length];

        using var aesGcm = new AesGcm(_aesKey, tagSizeInBytes: 16);
        aesGcm.Encrypt(nonce, plaintextBytes, ciphertext, tag);

        // Layout: [nonce (12B)][tag (16B)][ciphertext (NB)]
        var payload = new byte[nonce.Length + tag.Length + ciphertext.Length];
        Buffer.BlockCopy(nonce, 0, payload, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, payload, nonce.Length, tag.Length);
        Buffer.BlockCopy(ciphertext, 0, payload, nonce.Length + tag.Length, ciphertext.Length);

        return Convert.ToBase64String(payload);
    }

    public string Decrypt(string encryptedBase64)
    {
        if (string.IsNullOrWhiteSpace(encryptedBase64))
            throw new ArgumentException("Encrypted payload cannot be empty.", nameof(encryptedBase64));

        var payload = Convert.FromBase64String(encryptedBase64);
        if (payload.Length <= 28)
            throw new CryptographicException("Invalid AES-GCM payload length.");

        var nonce = new byte[12];
        var tag = new byte[16];
        var ciphertext = new byte[payload.Length - 28];

        Buffer.BlockCopy(payload, 0, nonce, 0, 12);
        Buffer.BlockCopy(payload, 12, tag, 0, 16);
        Buffer.BlockCopy(payload, 28, ciphertext, 0, ciphertext.Length);

        var plaintextBytes = new byte[ciphertext.Length];
        using var aesGcm = new AesGcm(_aesKey, tagSizeInBytes: 16);
        aesGcm.Decrypt(nonce, ciphertext, tag, plaintextBytes);

        return Encoding.UTF8.GetString(plaintextBytes);
    }
}
