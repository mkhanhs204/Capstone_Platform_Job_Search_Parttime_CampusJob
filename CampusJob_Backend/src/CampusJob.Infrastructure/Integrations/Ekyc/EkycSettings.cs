namespace CampusJob.Infrastructure.Integrations.Ekyc;

public class EkycSettings
{
    public string BaseUrl { get; set; } = "http://localhost:8001";
    public string InternalSecretKey { get; set; } = "your-ekyc-internal-secret-key";
    public int TimeoutSeconds { get; set; } = 60;

    /// <summary>Server secret key used for HMAC-SHA256 hashing of CCCD numbers (Anti-ban-evasion).</summary>
    public string HashSecretKey { get; set; } = "your-ekyc-hash-secret-key";

    /// <summary>Server secret key used for AES-256-GCM encryption of CCCD numbers (Legal audit).</summary>
    public string EncryptionKey { get; set; } = "your-ekyc-encryption-key";
}
