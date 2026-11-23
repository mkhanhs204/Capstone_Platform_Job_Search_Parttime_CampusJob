using CampusJob.Application.Abstractions.Caching;
using CampusJob.Application.Abstractions.Security;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.Security;

public class RedisAnomalySpamTracker : IAnomalySpamTracker
{
    private readonly ICacheService _cache;
    private readonly ILogger<RedisAnomalySpamTracker> _logger;

    private const string MonitoredUsersKey = "rl:spam:monitored_users";
    private static readonly string[] KnownActions = ["APPLICATION_SUBMIT", "COMMUNITY_POST", "COMMUNITY_COMMENT", "GENERAL_REQUEST"];

    public RedisAnomalySpamTracker(ICacheService cache, ILogger<RedisAnomalySpamTracker> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    private static string ActionCounterKey(string userId, string action) =>
        $"rl:spam:user:{userId}:{action.ToUpperInvariant()}";

    public async Task RecordActivityAsync(
        string userId,
        string action,
        TimeSpan? window = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(action)) return;

        var effectiveWindow = window ?? TimeSpan.FromSeconds(60);
        var key = ActionCounterKey(userId, action);

        try
        {
            var count = (await _cache.GetAsync<int?>(key, cancellationToken) ?? 0) + 1;
            await _cache.SetAsync(key, count, effectiveWindow, cancellationToken);

            // Ghi nhận userId vào tập hợp monitored users để Worker quét nhanh
            var monitored = await _cache.GetAsync<List<string>>(MonitoredUsersKey, cancellationToken) ?? new List<string>();
            if (!monitored.Contains(userId))
            {
                monitored.Add(userId);
                await _cache.SetAsync(MonitoredUsersKey, monitored, TimeSpan.FromMinutes(10), cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Lỗi ghi nhận hành vi bất thường/spam vào cache cho user {UserId}, action {Action}.", userId, action);
        }
    }

    public async Task<int> GetActivityCountAsync(
        string userId,
        string action,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(action)) return 0;
        var key = ActionCounterKey(userId, action);
        return await _cache.GetAsync<int?>(key, cancellationToken) ?? 0;
    }

    public async Task<IReadOnlyList<string>> GetMonitoredUsersAsync(CancellationToken cancellationToken = default)
    {
        var monitored = await _cache.GetAsync<List<string>>(MonitoredUsersKey, cancellationToken);
        return monitored ?? (IReadOnlyList<string>)Array.Empty<string>();
    }

    public async Task ClearUserActivityAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId)) return;

        foreach (var action in KnownActions)
        {
            await _cache.RemoveAsync(ActionCounterKey(userId, action), cancellationToken);
        }

        var monitored = await _cache.GetAsync<List<string>>(MonitoredUsersKey, cancellationToken);
        if (monitored != null && monitored.Remove(userId))
        {
            if (monitored.Count > 0)
            {
                await _cache.SetAsync(MonitoredUsersKey, monitored, TimeSpan.FromMinutes(10), cancellationToken);
            }
            else
            {
                await _cache.RemoveAsync(MonitoredUsersKey, cancellationToken);
            }
        }
    }
}
