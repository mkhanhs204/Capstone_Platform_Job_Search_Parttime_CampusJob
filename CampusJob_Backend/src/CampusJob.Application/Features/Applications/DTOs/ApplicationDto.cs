using CampusJob.Domain.Enums;
using System.Text.Json.Serialization;

namespace CampusJob.Application.Features.Applications.DTOs;

public record ApplicationDto(
    long Id,
    string JobSeekerId,
    long JobId,
    long? JobTimeSlotId = null,
    string JobTitle = "",
    string CompanyName = "",
    DateOnly WorkDate = default,
    TimeSpan StartTime = default,
    TimeSpan EndTime = default,
    decimal? Salary = null,
    ApplicationStatus Status = ApplicationStatus.Pending,
    DateTime AppliedAtUtc = default,
    DateTime? OfferExpiresAtUtc = null,
    string? CompanyLogoUrl = null,
    string? Address = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RecruiterContactDto? RecruiterContact = null
) : ApplicationWorkDetailsDto
{
    public string RecruiterName => CompanyName;
    public DateTime CreatedAtUtc => AppliedAtUtc;
}
