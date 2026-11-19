namespace CampusJob.Infrastructure.Security;

public class CccdSecurityOptions
{
    public const string SectionName = "Ekyc";

    /// <summary>
    /// Pepper key dùng cho HMAC-SHA256 hash số CCCD để kiểm tra trùng lặp chống lách lệnh cấm.
    /// </summary>
    public string HashSecretKey { get; set; } = string.Empty;

    /// <summary>
    /// Master key dùng cho AES-256-GCM mã hóa số CCCD theo Nghị định 13/2023/NĐ-CP.
    /// </summary>
    public string EncryptionKey { get; set; } = string.Empty;
}
