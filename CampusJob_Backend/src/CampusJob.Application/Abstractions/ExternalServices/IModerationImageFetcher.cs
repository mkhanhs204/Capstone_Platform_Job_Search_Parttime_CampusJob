using CampusJob.Application.Abstractions.ExternalServices;

namespace CampusJob.Application.Abstractions.ExternalServices;

public interface IModerationImageFetcher
{
    Task<AiModerationImage?> FetchAsync(string imageUrl, CancellationToken cancellationToken = default);
}
