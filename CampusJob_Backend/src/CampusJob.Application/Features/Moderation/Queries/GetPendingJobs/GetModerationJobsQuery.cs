namespace CampusJob.Application.Features.Moderation.Queries.GetPendingJobs;

using CampusJob.Application.Features.Moderation.DTOs;

public sealed class GetModerationJobsQuery : ModerationJobFilters
{
    public long? AfterId { get; set; }
    public int Limit { get; set; } = 10;
}
