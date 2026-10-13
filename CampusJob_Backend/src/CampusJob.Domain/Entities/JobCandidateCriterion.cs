using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to job_candidate_criteria.</summary>
public class JobCandidateCriterion : BaseEntity<long>
{
    public long JobId { get; set; }
    public string CriterionName { get; set; } = string.Empty;
    public string CriterionValue { get; set; } = string.Empty;
    public bool IsRequired { get; set; } = false;
    public Job Job { get; set; } = null!;
    public ICollection<ApplicationCriteriaResult> ApplicationCriteriaResults { get; set; } = new List<ApplicationCriteriaResult>();
}
