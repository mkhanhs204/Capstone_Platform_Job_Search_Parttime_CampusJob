using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobSeekers.DTOs;

public sealed record WorkExperienceDto(long Id, string Role, string Organization, EmploymentType EmploymentType,
    DateOnly StartDate, DateOnly? EndDate, bool IsCurrent, string? RecurringShift, string? Description,
    DateTime CreatedAtUtc, DateTime UpdatedAtUtc, Guid Version)
{
    public IReadOnlyList<WorkExperienceEvidenceDto> Evidence { get; init; } = Array.Empty<WorkExperienceEvidenceDto>();
    public static WorkExperienceDto From(JobSeekerWorkExperience experience) => new(
        experience.Id, experience.Role, experience.Organization, experience.EmploymentType,
        experience.StartDate, experience.EndDate, experience.IsCurrent, experience.RecurringShift,
        experience.Description, experience.CreatedAtUtc, experience.UpdatedAtUtc, experience.Version)
        { Evidence = experience.Evidence.OrderBy(e => e.UploadedAtUtc).ThenBy(e => e.Id).Select(WorkExperienceEvidenceDto.From).ToList() };
}

// Preview excludes mutation tokens and audit metadata.
public sealed record ProfileWorkExperienceDto(long Id, string Role, string Organization, EmploymentType EmploymentType,
    DateOnly StartDate, DateOnly? EndDate, bool IsCurrent, string? RecurringShift, string? Description)
{
    public IReadOnlyList<WorkExperienceEvidenceDto> Evidence { get; init; } = Array.Empty<WorkExperienceEvidenceDto>();
    public static ProfileWorkExperienceDto From(JobSeekerWorkExperience experience) => new(
        experience.Id, experience.Role, experience.Organization, experience.EmploymentType,
        experience.StartDate, experience.EndDate, experience.IsCurrent, experience.RecurringShift, experience.Description)
        { Evidence = experience.Evidence.OrderBy(e => e.UploadedAtUtc).ThenBy(e => e.Id).Select(WorkExperienceEvidenceDto.From).ToList() };
}

public sealed record WorkExperienceEvidenceDto(long Id, string OriginalFileName, string ContentType, DateTime UploadedAtUtc)
{
    public static WorkExperienceEvidenceDto From(JobSeekerWorkExperienceEvidence evidence) =>
        new(evidence.Id, evidence.OriginalFileName, evidence.ContentType, evidence.UploadedAtUtc);
}
