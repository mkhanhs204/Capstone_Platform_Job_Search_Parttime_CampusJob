using CampusJob.Domain.Enums;
using System.Text.Json.Serialization;

namespace CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.CreateWorkExperience;

public sealed record CreateWorkExperienceCommand(
    [property: JsonRequired] string? Role,
    [property: JsonRequired] string? Organization,
    [property: JsonRequired] EmploymentType? EmploymentType,
    [property: JsonRequired] DateOnly? StartDate,
    DateOnly? EndDate,
    [property: JsonRequired] bool IsCurrent,
    string? RecurringShift = null, string? Description = null);
