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

    // Tinh toan si so theo ca lam
    public (int ConfirmedCount, int ActiveOfferedCount, int AvailableVacancies) GetCapacityStats(DateTime nowUtc)
    {
        var shiftApps = Applications ?? Array.Empty<Application>();
        var confirmedCount = shiftApps.Count(a =>
            a.Status == ApplicationStatus.Confirmed || a.Status == ApplicationStatus.Completed);
        var activeOfferedCount = shiftApps.Count(a =>
            a.Status == ApplicationStatus.Offered &&
            (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc.Value > nowUtc));
        var availableVacancies = Math.Max(0, Vacancies - (confirmedCount + activeOfferedCount));
        return (confirmedCount, activeOfferedCount, availableVacancies);
    }
}
