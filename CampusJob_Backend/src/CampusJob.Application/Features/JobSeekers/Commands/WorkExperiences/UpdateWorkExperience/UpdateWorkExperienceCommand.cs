using CampusJob.Domain.Enums;
using System.Text.Json.Serialization;

namespace CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.UpdateWorkExperience;

public sealed record UpdateWorkExperienceCommand(
    [property: JsonRequired] string? Role,
    [property: JsonRequired] string? Organization,
    [property: JsonRequired] EmploymentType? EmploymentType,
    [property: JsonRequired] DateOnly? StartDate,
    DateOnly? EndDate,
    [property: JsonRequired] bool IsCurrent,
    [property: JsonRequired] Guid Version,
    string? RecurringShift = null, string? Description = null);
