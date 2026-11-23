namespace CampusJob.Application.Features.Jobs.Commands.DeleteDraftJobPosting;

public record DeleteDraftJobPostingCommand(long JobId);

public record DeleteDraftJobPostingResultDto
{
    public long JobId { get; init; }
    public string Message { get; init; } = string.Empty;
}
