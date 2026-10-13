using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to jobseeker_skills.</summary>
public class JobSeekerSkill
{
    public string JobSeekerId { get; set; } = string.Empty;
    public long SkillId { get; set; }
    public ProficiencyLevel? ProficiencyLevel { get; set; }
    public JobSeeker JobSeeker { get; set; } = null!;
    public Skill Skill { get; set; } = null!;
}
