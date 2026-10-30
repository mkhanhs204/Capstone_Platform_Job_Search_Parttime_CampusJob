namespace CampusJob.Application.Features.Jobs.DTOs;

public sealed record CreateJobPostingResultDto(
    long JobId,
    string Status,
    string AiModerationStatus,
    string ManagerModerationStatus,
    bool QuotaConsumed);