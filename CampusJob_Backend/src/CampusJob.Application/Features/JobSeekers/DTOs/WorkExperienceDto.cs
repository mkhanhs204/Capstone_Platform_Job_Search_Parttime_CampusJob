using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobSeekers.DTOs;

public sealed record WorkExperienceDto(long Id, string Role, string Organization, EmploymentType EmploymentType,
    DateOnly StartDate, DateOnly? EndDate, bool IsCurrent, string? RecurringShift, string? Description,
    DateTime CreatedAtUtc, DateTime UpdatedAtUtc, Guid Version)
{
    public static WorkExperienceDto From(JobSeekerWorkExperience experience) => new(
        experience.Id, experience.Role, experience.Organization, experience.EmploymentType,
        experience.StartDate, experience.EndDate, experience.IsCurrent, experience.RecurringShift,
        experience.Description, experience.CreatedAtUtc, experience.UpdatedAtUtc, experience.Version);
}

// Preview excludes mutation tokens and audit metadata.
public sealed record ProfileWorkExperienceDto(long Id, string Role, string Organization, EmploymentType EmploymentType,
    DateOnly StartDate, DateOnly? EndDate, bool IsCurrent, string? RecurringShift, string? Description)
{
    public static ProfileWorkExperienceDto From(JobSeekerWorkExperience experience) => new(
        experience.Id, experience.Role, experience.Organization, experience.EmploymentType,
        experience.StartDate, experience.EndDate, experience.IsCurrent, experience.RecurringShift, experience.Description);
}
