using CampusJob.Domain.Common;

namespace CampusJob.Domain.Entities;

public class JobSeekerWorkExperienceEvidence : BaseEntity<long>
{
    public long WorkExperienceId { get; set; }
    public string StorageReference { get; set; } = null!;
    public string OriginalFileName { get; set; } = null!;
    public string ContentType { get; set; } = null!;
    public DateTime UploadedAtUtc { get; set; }
    public JobSeekerWorkExperience WorkExperience { get; set; } = null!;
}

// No parent FK: cleanup must survive deletion of the experience or its owner.
public class WorkExperienceEvidenceCleanup : BaseEntity<long>
{
    public string OwnerId { get; set; } = null!;
    public long WorkExperienceId { get; set; }
    public string StorageReference { get; set; } = null!;
    public int Attempts { get; set; }
    public DateTime NextAttemptAtUtc { get; set; }
}
