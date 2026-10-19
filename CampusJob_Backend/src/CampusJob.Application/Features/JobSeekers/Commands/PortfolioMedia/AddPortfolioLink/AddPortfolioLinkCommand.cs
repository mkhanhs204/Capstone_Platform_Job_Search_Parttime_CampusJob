namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;

public sealed record AddPortfolioLinkCommand(
    string Url,
    string? Caption);
