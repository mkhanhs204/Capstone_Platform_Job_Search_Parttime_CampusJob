using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Events;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to applications.</summary>
public class Application : BaseEntity<long>
{
    public string JobSeekerId { get; set; } = string.Empty;
    public long JobId { get; set; }
    public long JobTimeSlotId { get; set; }
    public ApplicationStatus Status { get; private set; } = ApplicationStatus.Pending;
    public string? CoverLetter { get; set; }
    public string? CvSnapshotUrl { get; set; }
    public DateTime AppliedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? OfferedAtUtc { get; set; }
    public DateTime? OfferExpiresAtUtc { get; set; }
    public DateTime? RespondedAtUtc { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string? StatusReason { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public JobSeeker JobSeeker { get; set; } = null!;
    public Job Job { get; set; } = null!;
    public JobTimeSlot JobTimeSlot { get; set; } = null!;
    public ICollection<ApplicationStatusHistory> ApplicationStatusHistories { get; set; } = new List<ApplicationStatusHistory>();
    public AiScreeningTask? AiScreeningTask { get; set; }
    public ICollection<ApplicationCriteriaResult> ApplicationCriteriaResults { get; set; } = new List<ApplicationCriteriaResult>();
    public Review? Review { get; set; }
    public ICollection<NotificationOutbox> NotificationOutboxes { get; set; } = new List<NotificationOutbox>();

    public void ChangeStatus(ApplicationStatus newStatus)
        => ChangeStatus(newStatus, DateTime.UtcNow);

    public void ChangeStatus(ApplicationStatus newStatus, DateTime occurredAtUtc)
    {
        if (Status == newStatus) return;
        var previousStatus = Status;
        Status = newStatus;
        UpdatedAtUtc = occurredAtUtc;
        AddDomainEvent(new ApplicationStatusChangedEvent(Id, JobSeekerId, previousStatus, newStatus, UpdatedAtUtc));
    }
}
