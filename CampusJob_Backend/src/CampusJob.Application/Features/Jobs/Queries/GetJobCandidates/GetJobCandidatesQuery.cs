using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Queries.GetJobCandidates
{
    public record GetJobCandidatesQuery
    {
        [JsonIgnore]
        public long JobId { get; init; }
        public long? JobTimeSlotId { get; init; }
        public long? JobRecurringShiftId { get; init; }
        public ApplicationStatus? Status { get; init; }
        public string? Keyword { get; init; }
        public IReadOnlyList<long>? MatchedCriterionIds { get; init; }
        public string? MatchMode { get; init; } = "AND";
        public AiScreeningTaskStatus? AiScreeningStatus { get; init; }
        public bool? OnlyRequiredCriteriaMatched { get; init; }
        public string? SortBy { get; init; }
        public int PageNumber { get; init; } = 1;
        public int PageSize { get; init; } = 10;
    }
}
