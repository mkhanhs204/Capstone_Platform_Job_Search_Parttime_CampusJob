using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Events;

namespace CampusJob.Domain.Entities;

public class Application : BaseEntity
{
    public Guid JobSeekerId { get; set; }
    public JobSeeker JobSeeker { get; set; } = null!;

    public Guid JobTimeSlotId { get; set; }
    public JobTimeSlot JobTimeSlot { get; set; } = null!;

    public ApplicationStatus Status { get; private set; } = ApplicationStatus.Pending;
    public string? CoverNote { get; set; }
    public double? AiScreeningScore { get; set; }
    public string? AiScreeningFeedback { get; set; }

    public void ChangeStatus(ApplicationStatus newStatus)
    {
        if (Status == newStatus) return;
        var oldStatus = Status;
        Status = newStatus;
        UpdatedAtUtc = DateTime.UtcNow;

        AddDomainEvent(new ApplicationStatusChangedEvent(Id, JobSeekerId, oldStatus, newStatus, DateTime.UtcNow));
    }
}
