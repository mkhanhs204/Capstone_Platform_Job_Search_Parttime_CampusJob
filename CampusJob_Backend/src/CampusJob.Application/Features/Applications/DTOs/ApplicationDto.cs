using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Applications.DTOs;

public record ApplicationDto(
    long Id,
    string JobSeekerId,
    long JobId,
    long JobTimeSlotId,
    string JobTitle,
    string CompanyName,
    DateOnly WorkDate,
    TimeSpan StartTime,
    TimeSpan EndTime,
    decimal? Salary,
    ApplicationStatus Status,
    DateTime AppliedAtUtc,
    DateTime? OfferExpiresAtUtc = null
)
{
    public string RecruiterName => CompanyName;
    public DateTime CreatedAtUtc => AppliedAtUtc;
}
