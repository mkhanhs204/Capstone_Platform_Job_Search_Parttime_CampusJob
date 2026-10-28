using System.Text.Json.Serialization;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;

public sealed record AddPortfolioLinkCommand(
    [property: JsonRequired] string Url,
    string? Caption);
