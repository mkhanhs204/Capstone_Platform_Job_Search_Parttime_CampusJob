using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to jobseeker_schedules.</summary>
public class JobSeekerSchedule : BaseEntity<long>
{
    public string JobSeekerId { get; set; } = string.Empty;
    public ScheduleDay DayOfWeek { get; set; }
    public JobSeeker JobSeeker { get; set; } = null!;
    public ICollection<JobSeekerBusySlot> JobSeekerBusySlots { get; set; } = new List<JobSeekerBusySlot>();
}
