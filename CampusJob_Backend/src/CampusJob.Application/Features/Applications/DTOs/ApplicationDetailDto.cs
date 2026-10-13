using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Applications.DTOs;

public record ApplicationDetailDto(
    long Id,
    string JobSeekerId,
    string JobSeekerName,
    long JobTimeSlotId,
    string JobTitle,
    string JobDescription,
    string CompanyName,
    DateOnly WorkDate,
    TimeSpan StartTime,
    TimeSpan EndTime,
    decimal SalaryPerHour,
    string? CoverNote,
    ApplicationStatus Status,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc
);
