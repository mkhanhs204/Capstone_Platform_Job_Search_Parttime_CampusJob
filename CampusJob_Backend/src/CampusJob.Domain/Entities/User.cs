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
    public const int MaxWarnings = 5;
    private const int WarningDecayDays = 3;
    public int WarningCount { get; set; }
    public DateTime? NextWarningDecayAtUtc { get; set; }

    public void ChangeAccountStatus(AccountStatus status, DateTime nowUtc)
    {
        if (AccountStatus == AccountStatus.Blocked && status == AccountStatus.Active)
        {
            WarningCount = 0;
            NextWarningDecayAtUtc = null;
        }
        AccountStatus = status;
        UpdatedAtUtc = nowUtc;
    }

    public void ApplyWarningDecay(DateTime nowUtc)
    {
        if (NextWarningDecayAtUtc is not { } due || nowUtc < due)
            return;

        // Preserve the schedule even if the worker was offline for several periods.
        var elapsedPeriods = 1 + (nowUtc - due).Days / WarningDecayDays;
        WarningCount = Math.Max(0, WarningCount - elapsedPeriods);
        NextWarningDecayAtUtc = WarningCount == 0 ? null : due.AddDays(elapsedPeriods * WarningDecayDays);
        UpdatedAtUtc = nowUtc;
    }

    /// <summary>Ghi nhận một cảnh cáo và trả về true nếu tài khoản vừa bị khóa.</summary>
    public bool RecordWarning(DateTime nowUtc)
    {
        ApplyWarningDecay(nowUtc);
        WarningCount++;
        NextWarningDecayAtUtc = nowUtc.AddDays(WarningDecayDays);
        UpdatedAtUtc = nowUtc;
        if (WarningCount < MaxWarnings || AccountStatus == AccountStatus.Blocked)
            return false;

        AccountStatus = AccountStatus.Blocked;
        return true;
    }

    public DateTime? EmailVerifiedAtUtc { get; set; }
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
