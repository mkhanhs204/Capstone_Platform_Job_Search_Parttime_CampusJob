using System.Text.Json.Serialization;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileSkills;

public sealed record UpdateProfileSkillsCommand(
    [property: JsonRequired] IReadOnlyList<UpdateProfileSkillItem>? Skills);

public sealed record UpdateProfileSkillItem(
    [property: JsonRequired] long SkillId,
    ProficiencyLevel? ProficiencyLevel = null);
