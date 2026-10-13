using CampusJob.Domain.Common;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Domain.Entities;

public class JobSeeker : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public string StudentId { get; set; } = string.Empty;
    public string University { get; set; } = string.Empty;
    public string Major { get; set; } = string.Empty;
    public string? Bio { get; set; }
    public string? CvUrl { get; set; }
    public GeoLocation? PreferredLocation { get; set; }

    public ICollection<Application> Applications { get; set; } = new List<Application>();
    public ICollection<JobSeekerSchedule> Schedules { get; set; } = new List<JobSeekerSchedule>();
}
