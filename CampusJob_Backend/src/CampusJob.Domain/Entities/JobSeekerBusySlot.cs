using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to jobseeker_busy_slots.</summary>
public class JobSeekerBusySlot
{
    public long ScheduleId { get; set; }
    public long TimeSlotId { get; set; }
    public JobSeekerSchedule Schedule { get; set; } = null!;
    public TimeSlot TimeSlot { get; set; } = null!;
}
