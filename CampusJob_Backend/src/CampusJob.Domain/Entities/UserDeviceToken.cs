using CampusJob.Domain.Common;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to user_device_tokens for FCM push notifications.</summary>
public class UserDeviceToken : BaseEntity<long>
{
    public string UserId { get; set; } = string.Empty;
    public string DeviceToken { get; set; } = string.Empty;
    public string Platform { get; set; } = "android";
    public string? DeviceId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime LastSeenAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public User User { get; set; } = null!;
}
