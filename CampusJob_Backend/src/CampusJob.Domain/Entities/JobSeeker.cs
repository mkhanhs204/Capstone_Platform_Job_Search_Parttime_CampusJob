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
    public ICollection<JobSeekerWorkExperience> WorkExperiences { get; set; } = new List<JobSeekerWorkExperience>();
    public JobSeekerPreference? JobSeekerPreference { get; set; }
    public ICollection<JobSeekerPreferredCategory> JobSeekerPreferredCategories { get; set; } = new List<JobSeekerPreferredCategory>();
    public ICollection<JobSeekerSchedule> JobSeekerSchedules { get; set; } = new List<JobSeekerSchedule>();
    public ICollection<JobSeekerSpecificBusyDate> JobSeekerSpecificBusyDates { get; set; } = new List<JobSeekerSpecificBusyDate>();
    public ICollection<Application> Applications { get; set; } = new List<Application>();
    public ICollection<SavedJob> SavedJobs { get; set; } = new List<SavedJob>();

    public JobSeekerCv SetCurrentCv(string resourceReference, string originalFileName, DateTime uploadedAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceReference);
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        JobSeekerCv ??= new JobSeekerCv { JobSeekerId = Id, JobSeeker = this };
        JobSeekerCv.FileUrl = resourceReference;
        JobSeekerCv.OriginalFileName = originalFileName;
        // Match the existing MySQL DATETIME (whole-second) precision in both PUT and later GET responses.
        JobSeekerCv.UploadedAtUtc = new DateTime(
            uploadedAtUtc.Ticks - uploadedAtUtc.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
        // Historical applications retain their own immutable resource reference.
        return JobSeekerCv;
    }

    public JobSeekerCv? RemoveCurrentCv()
    {
        // Detach only the current CV from the profile. Application snapshots keep their own reference
        // and the stored document is intentionally not touched here.
        var currentCv = JobSeekerCv;
        JobSeekerCv = null;
        return currentCv;
    }

    public void UpdateSelfIntroduction(string? selfIntroduction)
    {
        var normalizedIntroduction = selfIntroduction?.Trim();
        SelfIntroduction = string.IsNullOrEmpty(normalizedIntroduction)
            ? null
            : normalizedIntroduction;
    }

    public bool SetProfileVisibility(ProfileVisibility visibility, DateTime utcNow)
    {
        if (!Enum.IsDefined(visibility))
            throw new ArgumentOutOfRangeException(nameof(visibility));

        if (ProfileVisibility == visibility)
            return false;

        ProfileVisibility = visibility;
        // Preserve the last publication time when hiding; repeated requests are no-ops.
        if (visibility == ProfileVisibility.Public)
            PublishedAtUtc = utcNow;

        return true;
    }

    public void SetSkill(Skill skill, ProficiencyLevel? proficiencyLevel)
    {
        ArgumentNullException.ThrowIfNull(skill);
        if (skill.Id <= 0)
            throw new ArgumentOutOfRangeException(nameof(skill), "Skill ID must be greater than zero.");
        if (proficiencyLevel.HasValue && !Enum.IsDefined(proficiencyLevel.Value))
            throw new ArgumentOutOfRangeException(nameof(proficiencyLevel));

        var selection = JobSeekerSkills.SingleOrDefault(selected => selected.SkillId == skill.Id);
        if (selection is not null)
        {
            selection.ProficiencyLevel = proficiencyLevel;
            return;
        }

        JobSeekerSkills.Add(new JobSeekerSkill
        {
            JobSeekerId = Id,
            JobSeeker = this,
            SkillId = skill.Id,
            Skill = skill,
            ProficiencyLevel = proficiencyLevel
        });
    }

    public JobSeekerSkill? RemoveSkill(long skillId)
    {
        var selection = JobSeekerSkills.SingleOrDefault(selected => selected.SkillId == skillId);
        if (selection is not null)
            JobSeekerSkills.Remove(selection);

        return selection;
    }

    public JobSeekerPortfolioMedia AddPortfolioMedia(
        PortfolioMediaType mediaType,
        string mediaUrl,
        string? caption)
    {
        NormalizePortfolioMediaOrder();

        var portfolioMedia = new JobSeekerPortfolioMedia
        {
            JobSeekerId = Id,
            JobSeeker = this,
            MediaType = mediaType,
            MediaUrl = mediaUrl,
            DisplayOrder = JobSeekerPortfolioMedia.Count
        };

        portfolioMedia.UpdateCaption(caption);
        JobSeekerPortfolioMedia.Add(portfolioMedia);

        return portfolioMedia;
    }

    public void ReorderPortfolioMedia(IReadOnlyList<long> orderedMediaIds)
    {
        ArgumentNullException.ThrowIfNull(orderedMediaIds);

        var mediaById = JobSeekerPortfolioMedia.ToDictionary(media => media.Id);
        if (orderedMediaIds.Count != mediaById.Count ||
            orderedMediaIds.Distinct().Count() != orderedMediaIds.Count ||
            orderedMediaIds.Any(mediaId => !mediaById.ContainsKey(mediaId)))
        {
            throw new ArgumentException(
                "The ordered media IDs must exactly match the job seeker's portfolio media.",
                nameof(orderedMediaIds));
        }

        for (var displayOrder = 0; displayOrder < orderedMediaIds.Count; displayOrder++)
        {
            mediaById[orderedMediaIds[displayOrder]].DisplayOrder = displayOrder;
        }
    }

    public JobSeekerPortfolioMedia? RemovePortfolioMedia(long mediaId)
    {
        var portfolioMedia = JobSeekerPortfolioMedia.SingleOrDefault(media => media.Id == mediaId);
        if (portfolioMedia is null)
        {
            return null;
        }

        JobSeekerPortfolioMedia.Remove(portfolioMedia);
        NormalizePortfolioMediaOrder();

        return portfolioMedia;
    }

    private void NormalizePortfolioMediaOrder()
    {
        var orderedMedia = JobSeekerPortfolioMedia
            .OrderBy(media => media.DisplayOrder)
            .ThenBy(media => media.Id)
            .ToList();

        for (var displayOrder = 0; displayOrder < orderedMedia.Count; displayOrder++)
        {
            orderedMedia[displayOrder].DisplayOrder = displayOrder;
        }
    }
}
