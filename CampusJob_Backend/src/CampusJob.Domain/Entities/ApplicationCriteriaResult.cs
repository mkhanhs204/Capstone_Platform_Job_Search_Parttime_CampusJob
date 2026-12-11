using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to application_criteria_results.</summary>
public class ApplicationCriteriaResult : BaseEntity<long>
{
    public long ApplicationId { get; set; }
    public long CriterionId { get; set; }
    public CriteriaMatchStatus MatchStatus { get; set; }
    public decimal? MatchPercentage { get; set; }
    public string? AiReason { get; set; }
    public DateTime EvaluatedAtUtc { get; set; } = DateTime.UtcNow;
    public Application Application { get; set; } = null!;
    public JobCandidateCriterion Criterion { get; set; } = null!;
}
