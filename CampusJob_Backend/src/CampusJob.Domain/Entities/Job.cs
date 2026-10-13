using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Domain.Entities;

public class Job : BaseEntity
{
    public Guid RecruiterId { get; set; }
    public Recruiter Recruiter { get; set; } = null!;

    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public GeoLocation Location { get; set; } = null!;
    public Money SalaryPerHour { get; set; } = null!;
    public JobStatus Status { get; set; } = JobStatus.Draft;
    public DateTime? ExpirationDateUtc { get; set; }

    public ICollection<JobTimeSlot> TimeSlots { get; set; } = new List<JobTimeSlot>();
}
