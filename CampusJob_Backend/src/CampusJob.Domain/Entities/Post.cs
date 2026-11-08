using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to posts.</summary>
public class Post : BaseEntity<long>
{
    public string UserId { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public PostType Type { get; set; }
    public bool IsHidden { get; set; } = false;
    public PostModerationStatus ModerationStatus { get; set; }
    public decimal? AiConfidenceScore { get; set; }
    public string? AiModerationResultJson { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public User User { get; set; } = null!;
    public ICollection<PostComment> PostComments { get; set; } = new List<PostComment>();
    public ICollection<PostLike> PostLikes { get; set; } = new List<PostLike>();
}
