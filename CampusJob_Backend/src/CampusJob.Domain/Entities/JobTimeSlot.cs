using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to job_time_slots.</summary>
public class JobTimeSlot : BaseEntity<long>
{
    public long JobId { get; set; }
    public DateOnly WorkDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public int Vacancies { get; set; }
    public Job Job { get; set; } = null!;
    public ICollection<Application> Applications { get; set; } = new List<Application>();
}
