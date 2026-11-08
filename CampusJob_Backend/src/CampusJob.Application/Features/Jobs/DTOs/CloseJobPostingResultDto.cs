using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.DTOs;

public record CloseJobPostingResultDto(
    long JobId,
    JobStatus Status,
    string Message
);
