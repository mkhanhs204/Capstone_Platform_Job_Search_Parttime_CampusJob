using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Applications.DTOs;

public record ApplicationDto(
    long Id,
    string JobSeekerId,
    long JobTimeSlotId,
    string JobTitle,
    DateOnly WorkDate,
    TimeSpan StartTime,
    TimeSpan EndTime,
    decimal SalaryPerHour,
    ApplicationStatus Status,
    DateTime CreatedAtUtc
);
