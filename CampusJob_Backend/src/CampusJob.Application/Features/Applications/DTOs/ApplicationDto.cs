using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Applications.DTOs;

public record ApplicationDto(
    Guid Id,
    Guid JobSeekerId,
    Guid JobTimeSlotId,
    string JobTitle,
    DateOnly WorkDate,
    TimeSpan StartTime,
    TimeSpan EndTime,
    decimal SalaryPerHour,
    ApplicationStatus Status,
    DateTime CreatedAtUtc
);
