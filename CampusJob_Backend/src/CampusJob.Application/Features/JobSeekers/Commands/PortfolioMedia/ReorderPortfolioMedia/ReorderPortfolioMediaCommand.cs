namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;

public sealed record ReorderPortfolioMediaCommand(
    IReadOnlyList<long> OrderedMediaIds);
