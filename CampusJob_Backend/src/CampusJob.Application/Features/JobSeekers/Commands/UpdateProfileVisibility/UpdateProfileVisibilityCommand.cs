using System.Text.Json.Serialization;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileVisibility;

public sealed record UpdateProfileVisibilityCommand(
    [property: JsonRequired] ProfileVisibility? ProfileVisibility);
