using System.Text.Json.Serialization;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;

public sealed record ReorderPortfolioMediaCommand(
    [property: JsonRequired] IReadOnlyList<long> OrderedMediaIds);
