using CampusJob.Domain.Common;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Domain.Entities;

public class JobSeekerSchedule : BaseEntity
{
    public Guid JobSeekerId { get; set; }
    public JobSeeker JobSeeker { get; set; } = null!;

    public DayOfWeek DayOfWeek { get; set; }
    public TimeRange AvailableTime { get; set; } = null!;
    public bool IsRecurring { get; set; } = true;
    public DateOnly? SpecificDate { get; set; }
}
