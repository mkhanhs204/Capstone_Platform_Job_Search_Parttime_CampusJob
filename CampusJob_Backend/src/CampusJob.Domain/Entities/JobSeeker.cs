using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to jobseeker.</summary>
public class JobSeeker : BaseEntity<string>
{
    public const int SelfIntroductionMaxLength = 1000;

    public string? Address { get; set; }
    public Point Location { get; set; } = null!;
    public string? SelfIntroduction { get; set; }
    public ProfileVisibility ProfileVisibility { get; set; } = ProfileVisibility.Hidden;
    public DateTime? PublishedAtUtc { get; set; }
    public User User { get; set; } = null!;
    public ICollection<JobSeekerSkill> JobSeekerSkills { get; set; } = new List<JobSeekerSkill>();
    public JobSeekerCv? JobSeekerCv { get; set; }
    public ICollection<JobSeekerPortfolioMedia> JobSeekerPortfolioMedia { get; set; } = new List<JobSeekerPortfolioMedia>();
    public JobSeekerPreference? JobSeekerPreference { get; set; }
    public ICollection<JobSeekerPreferredCategory> JobSeekerPreferredCategories { get; set; } = new List<JobSeekerPreferredCategory>();
    public ICollection<JobSeekerSchedule> JobSeekerSchedules { get; set; } = new List<JobSeekerSchedule>();
    public ICollection<JobSeekerSpecificBusyDate> JobSeekerSpecificBusyDates { get; set; } = new List<JobSeekerSpecificBusyDate>();
    public ICollection<Application> Applications { get; set; } = new List<Application>();
    public ICollection<SavedJob> SavedJobs { get; set; } = new List<SavedJob>();

    public void UpdateSelfIntroduction(string? selfIntroduction)
    {
        var normalizedIntroduction = selfIntroduction?.Trim();
        SelfIntroduction = string.IsNullOrEmpty(normalizedIntroduction)
            ? null
            : normalizedIntroduction;
    }
}
