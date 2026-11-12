using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to job_recurring_shifts.</summary>
public class JobRecurringShift : BaseEntity<long>
{
    public long JobId { get; set; }
    public string ShiftName { get; set; } = string.Empty;
    public string DaysOfWeek { get; set; } = "[]";
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int Vacancies { get; set; } = 1;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Job Job { get; set; } = null!;
    public ICollection<Application> Applications { get; set; } = new List<Application>();

    public (int ConfirmedCount, int ActiveOfferedCount, int AvailableVacancies) GetCapacityStats(DateTime nowUtc)
    {
        var apps = Applications ?? Array.Empty<Application>();
        var confirmedCount = apps.Count(a =>
            a.Status == ApplicationStatus.Confirmed || a.Status == ApplicationStatus.Completed);
        var activeOfferedCount = apps.Count(a =>
            a.Status == ApplicationStatus.Offered &&
            (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc.Value > nowUtc));
        var availableVacancies = Math.Max(0, Vacancies - (confirmedCount + activeOfferedCount));
        return (confirmedCount, activeOfferedCount, availableVacancies);
    }
}
