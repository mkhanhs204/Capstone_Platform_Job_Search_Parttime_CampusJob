using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to job_required_skills.</summary>
public class JobRequiredSkill
{
    public long JobId { get; set; }
    public long SkillId { get; set; }
    public ProficiencyLevel? MinimumLevel { get; set; }
    public Job Job { get; set; } = null!;
    public Skill Skill { get; set; } = null!;
}
