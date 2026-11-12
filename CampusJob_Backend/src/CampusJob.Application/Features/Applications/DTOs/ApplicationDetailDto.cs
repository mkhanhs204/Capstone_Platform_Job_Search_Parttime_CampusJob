using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Applications.DTOs;

public sealed record ApplicationDetailDto(
    long Id,
    long JobId,
    long? JobTimeSlotId,
    string JobTitle,
    string JobDescription,
    string Address,
    string CompanyName,
    string? CompanyLogoUrl,
    string? CompanyWebsiteUrl,
    DateOnly WorkDate,
    TimeSpan StartTime,
    TimeSpan EndTime,
    decimal? Salary,
    string? CoverNote,
    ApplicationStatus Status,
    DateTime AppliedAtUtc,
    DateTime UpdatedAtUtc,
    DateTime? OfferedAtUtc,
    DateTime? OfferExpiresAtUtc,
    DateTime? RespondedAtUtc,
    DateTime? ConfirmedAtUtc,
    DateTime? CompletedAtUtc,
    bool HasCvSnapshot,
    AiScreeningTaskStatus? AiScreeningStatus,
    IReadOnlyList<ApplicationStatusHistoryDto> StatusHistory,
    IReadOnlyList<ApplicationCriterionResultDto> CriteriaResults
) : ApplicationWorkDetailsDto;
