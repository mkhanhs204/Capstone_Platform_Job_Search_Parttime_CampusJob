using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Applications.DTOs;

public record ApplicationDetailDto(
    Guid Id,
    Guid JobSeekerId,
    string JobSeekerName,
    Guid JobTimeSlotId,
    string JobTitle,
    string JobDescription,
    string CompanyName,
    DateOnly WorkDate,
    TimeSpan StartTime,
    TimeSpan EndTime,
    decimal SalaryPerHour,
    string? CoverNote,
    ApplicationStatus Status,
    double? AiScreeningScore,
    string? AiScreeningFeedback,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc
);
