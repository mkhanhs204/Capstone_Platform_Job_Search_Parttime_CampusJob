using System.Text.Json.Serialization;

namespace CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;

public sealed record UpdateSelfIntroductionCommand(
    [property: JsonRequired] string? SelfIntroduction);
