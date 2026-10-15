using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to recruiter_quotas.</summary>
public class RecruiterQuota
{
    public string RecruiterId { get; set; } = string.Empty;
    public int NormalPostsRemaining { get; set; } = 0;
    public int UrgentPostsRemaining { get; set; } = 0;
    public Recruiter Recruiter { get; set; } = null!;
}
