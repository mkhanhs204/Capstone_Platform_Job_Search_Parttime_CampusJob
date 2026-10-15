using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to jobseeker_specific_busy_dates.</summary>
public class JobSeekerSpecificBusyDate : BaseEntity<long>
{
    public string JobSeekerId { get; set; } = string.Empty;
    public DateOnly BusyDate { get; set; }
    public long TimeSlotId { get; set; }
    public string? Note { get; set; }
    public JobSeeker JobSeeker { get; set; } = null!;
    public TimeSlot TimeSlot { get; set; } = null!;
}
