using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.DTOs
{
    public record JobCriterionStatsItemDto
    {
        public long Id { get; init; }
        public string CriterionName { get; init; } = string.Empty;
        public string CriterionValue { get; init; } = string.Empty;
        public bool IsRequired { get; init; }
        public int MatchedCount { get; init; }
        public int NoMatchCount { get; init; }
        public int UnknownCount { get; init; }
    }
    public record JobCriteriaManagementDto
    {
        public long JobId { get; init; }
        public string JobStatus { get; init; } = string.Empty;
        public int TotalApplicationsCount { get; init; }
        public bool IsLocked { get; init; }
        public string? LockReason { get; init; }
        public string AiModerationStatus { get; init; } = string.Empty;
        public string ManagerModerationStatus { get; init; } = string.Empty;
        public IReadOnlyList<JobCriterionStatsItemDto> Criteria { get; init; } = Array.Empty<JobCriterionStatsItemDto>();
    }
}
