namespace CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.Evidence;

public sealed record UploadWorkExperienceEvidenceCommand(long WorkExperienceId, Guid Version, Stream? Content,
    string? FileName, string? ContentType, long Length);
public sealed record DeleteWorkExperienceEvidenceCommand(long WorkExperienceId, long EvidenceId, Guid Version);
