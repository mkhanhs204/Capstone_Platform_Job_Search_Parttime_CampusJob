using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class UserDeviceTokenRepository(CampusJobDbContext dbContext) : IUserDeviceTokenRepository
{
    public async Task UpsertAsync(string userId, string deviceToken, string platform, string? deviceId, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var normalizedToken = deviceToken.Trim();
        var normalizedPlatform = string.IsNullOrWhiteSpace(platform) ? "android" : platform.Trim().ToLowerInvariant();
        var normalizedDeviceId = string.IsNullOrWhiteSpace(deviceId) ? null : deviceId.Trim();

        var existing = await dbContext.UserDeviceTokens
            .FirstOrDefaultAsync(t => t.DeviceToken == normalizedToken, cancellationToken);

        if (existing is not null)
        {
            existing.UserId = userId;
            existing.Platform = normalizedPlatform;
            existing.DeviceId = normalizedDeviceId ?? existing.DeviceId;
            existing.IsActive = true;
            existing.LastSeenAtUtc = nowUtc;
            return;
        }

        await dbContext.UserDeviceTokens.AddAsync(new UserDeviceToken
        {
            UserId = userId,
            DeviceToken = normalizedToken,
            Platform = normalizedPlatform,
            DeviceId = normalizedDeviceId,
            IsActive = true,
            LastSeenAtUtc = nowUtc,
            CreatedAtUtc = nowUtc
        }, cancellationToken);
    }

    public async Task DeactivateAsync(string userId, string deviceToken, CancellationToken cancellationToken = default)
    {
        var normalizedToken = deviceToken.Trim();
        var existing = await dbContext.UserDeviceTokens
            .FirstOrDefaultAsync(t => t.DeviceToken == normalizedToken && t.UserId == userId, cancellationToken);
        if (existing is not null)
        {
            existing.IsActive = false;
        }
    }

    public async Task DeactivateTokensAsync(IEnumerable<string> deviceTokens, CancellationToken cancellationToken = default)
    {
        var list = deviceTokens.Where(t => !string.IsNullOrWhiteSpace(t)).Distinct().ToList();
        if (list.Count == 0) return;

        var rows = await dbContext.UserDeviceTokens
            .Where(t => list.Contains(t.DeviceToken) && t.IsActive)
            .ToListAsync(cancellationToken);

        foreach (var row in rows)
        {
            row.IsActive = false;
        }
    }

    public async Task<IReadOnlyList<UserDeviceToken>> GetActiveByUserIdAsync(string userId, CancellationToken cancellationToken = default)
    {
        return await dbContext.UserDeviceTokens
            .AsNoTracking()
            .Where(t => t.UserId == userId && t.IsActive)
            .OrderByDescending(t => t.LastSeenAtUtc)
            .ToListAsync(cancellationToken);
    }
}
