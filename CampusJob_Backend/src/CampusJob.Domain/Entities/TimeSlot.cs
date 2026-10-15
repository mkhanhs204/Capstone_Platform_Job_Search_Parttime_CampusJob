using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to time_slots.</summary>
public class TimeSlot : BaseEntity<long>
{
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public ICollection<JobSeekerBusySlot> JobSeekerBusySlots { get; set; } = new List<JobSeekerBusySlot>();
    public ICollection<JobSeekerSpecificBusyDate> JobSeekerSpecificBusyDates { get; set; } = new List<JobSeekerSpecificBusyDate>();
}
