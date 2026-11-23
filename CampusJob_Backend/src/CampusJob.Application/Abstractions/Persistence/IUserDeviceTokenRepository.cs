using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IUserDeviceTokenRepository
{
    Task UpsertAsync(string userId, string deviceToken, string platform, string? deviceId, DateTime nowUtc, CancellationToken cancellationToken = default);
    Task DeactivateAsync(string userId, string deviceToken, CancellationToken cancellationToken = default);
    Task DeactivateTokensAsync(IEnumerable<string> deviceTokens, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserDeviceToken>> GetActiveByUserIdAsync(string userId, CancellationToken cancellationToken = default);
}
