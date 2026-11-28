using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to jobs.</summary>
public class Job : BaseEntity<long>
{
    public string RecruiterId { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Requirements { get; set; }
    public string? CoverImageUrl { get; set; }
    public bool Urgent { get; set; } = false;
    public string Address { get; set; } = string.Empty;
    public Point Location { get; set; } = null!;
    public string? ProvinceCode { get; set; }
    public string? WardCode { get; set; }
    public string? LegacyDistrictCode { get; set; }
    public JobAreaResolutionSource AreaResolvedBy { get; set; } = JobAreaResolutionSource.Unresolved;
    public JobLocationSource LocationSource { get; set; } = JobLocationSource.LegacyUnverified;
    public DateTime? LocationConfirmedAtUtc { get; set; }
    public JobType JobType { get; set; } = JobType.SpecificShift;
    public int Vacancies { get; set; } = 1;
    public DateTime? Deadline { get; set; }
    public bool IsRemote { get; set; } = false;
    public decimal? Salary { get; set; }
    public SalaryType SalaryType { get; set; } = SalaryType.Hourly;
    public JobStatus Status { get; set; } = JobStatus.Draft;
    public bool IsHidden { get; set; } = false;
    public JobAiModerationStatus AiModerationStatus { get; set; } = JobAiModerationStatus.Pending;
    public decimal? AiConfidenceScore { get; set; }
    public string? AiModerationResultJson { get; set; }
    public JobManagerModerationStatus ManagerModerationStatus { get; set; } = JobManagerModerationStatus.NotRequired;
    public Guid Version { get; set; } = Guid.NewGuid();
    public int ViewCount { get; set; } = 0;
    public double FeaturedScore { get; set; } = 0;
    public DateTime? FeaturedScoreUpdatedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiredAtUtc { get; set; }
    public Recruiter Recruiter { get; set; } = null!;
    public Category Category { get; set; } = null!;
    public ICollection<JobTimeSlot> JobTimeSlots { get; set; } = new List<JobTimeSlot>();
    public ICollection<JobRecurringShift> RecurringShifts { get; set; } = new List<JobRecurringShift>();
    public ICollection<JobCandidateCriterion> JobCandidateCriteria { get; set; } = new List<JobCandidateCriterion>();
    public ICollection<Application> Applications { get; set; } = new List<Application>();
    public ICollection<SavedJob> SavedJobs { get; set; } = new List<SavedJob>();
}
