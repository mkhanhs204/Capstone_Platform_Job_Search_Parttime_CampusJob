using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to post_likes.</summary>
public class PostLike
{
    public long PostId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public Post Post { get; set; } = null!;
    public User User { get; set; } = null!;
}
