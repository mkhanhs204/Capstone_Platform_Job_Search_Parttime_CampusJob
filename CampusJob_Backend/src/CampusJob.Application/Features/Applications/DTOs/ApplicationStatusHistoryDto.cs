namespace CampusJob.Application.Features.Applications.DTOs;

public sealed record ApplicationStatusHistoryDto(
    long Id,
    string? OldStatus,
    string NewStatus,
    string? ReasonCode,
    DateTime CreatedAtUtc);
