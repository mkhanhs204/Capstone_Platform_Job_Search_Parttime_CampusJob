using CampusJob.Domain.Common;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Domain.Entities;

public class JobTimeSlot : BaseEntity
{
    public Guid JobId { get; set; }
    public Job Job { get; set; } = null!;

    public DateOnly WorkDate { get; set; }
    public TimeRange TimeRange { get; set; } = null!;
    public int RequiredSeekersCount { get; set; }

    public ICollection<Application> Applications { get; set; } = new List<Application>();
}
