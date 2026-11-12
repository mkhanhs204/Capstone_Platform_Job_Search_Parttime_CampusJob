using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Applications.DTOs;

// Additive metadata shared by application history and both sides of the offer flow.
// Legacy date/time fields remain on the existing DTOs during the client transition.
public record ApplicationWorkDetailsDto
{
    public JobType JobType { get; init; } = JobType.SpecificShift;
    public long? JobRecurringShiftId { get; init; }
    public string? RecurringShiftName { get; init; }
    public string? RecurringDaysOfWeek { get; init; }
    public DateOnly? RecurringStartDate { get; init; }
    public DateOnly? RecurringEndDate { get; init; }
    public DateTime? WorkStartsAtUtc { get; init; }
    public DateTime? WorkEndsAtUtc { get; init; }
    public DateTime? Deadline { get; init; }
    public bool IsRemote { get; init; }
    public SalaryType SalaryType { get; init; } = SalaryType.Hourly;
}
