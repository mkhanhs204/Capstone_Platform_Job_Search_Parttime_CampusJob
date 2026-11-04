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
    decimal SalaryPerHour,
    ApplicationStatus Status,
    DateTime CreatedAtUtc,
    DateTime? OfferExpiresAtUtc = null
);
