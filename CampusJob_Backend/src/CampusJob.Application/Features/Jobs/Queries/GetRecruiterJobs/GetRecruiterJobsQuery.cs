using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobs;

public record GetRecruiterJobsQuery
{
    public string? Keyword { get; init; }
    public JobStatus? Status { get; init; }
    public bool? IsHidden { get; init; }
    public JobAiModerationStatus? AiModerationStatus { get; init; }
    public RecruiterJobModerationFilter? ModerationFilter { get; init; }
    public bool PublicOnly { get; init; }
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 10;
}
