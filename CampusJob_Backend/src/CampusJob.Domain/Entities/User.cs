using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to users.</summary>
public class User : BaseEntity<string>
{
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? GoogleSubject { get; set; }
    public string? PasswordHash { get; set; }
    public string? FullName { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? PhoneNumber { get; set; }
    public Gender? Gender { get; set; }
    public string? AvatarUrl { get; set; }
    public AccountStatus AccountStatus { get; set; } = AccountStatus.PendingVerification;
    public DateTime? EmailVerifiedAtUtc { get; set; }
    public DateTime? PhoneVerifiedAtUtc { get; set; }
    public long RoleId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public Role Role { get; set; } = null!;
    public JobSeeker? JobSeeker { get; set; }
    public Recruiter? Recruiter { get; set; }
    public ICollection<ApplicationStatusHistory> ApplicationStatusHistories { get; set; } = new List<ApplicationStatusHistory>();
    public ICollection<Post> Posts { get; set; } = new List<Post>();
    public ICollection<PostComment> PostComments { get; set; } = new List<PostComment>();
    public ICollection<PostLike> PostLikes { get; set; } = new List<PostLike>();
    public ICollection<Report> Reports { get; set; } = new List<Report>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
    public ICollection<NotificationOutbox> NotificationOutboxes { get; set; } = new List<NotificationOutbox>();
    public ICollection<ModerationAction> ModerationActions { get; set; } = new List<ModerationAction>();
}
