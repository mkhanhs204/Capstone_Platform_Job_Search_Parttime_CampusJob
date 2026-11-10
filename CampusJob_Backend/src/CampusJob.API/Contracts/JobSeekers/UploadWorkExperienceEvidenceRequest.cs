using System.ComponentModel.DataAnnotations;

namespace CampusJob.API.Contracts.JobSeekers;

public sealed record UploadWorkExperienceEvidenceRequest
{
    [Required] public IFormFile File { get; init; } = null!;
    [Required] public Guid Version { get; init; }
}
