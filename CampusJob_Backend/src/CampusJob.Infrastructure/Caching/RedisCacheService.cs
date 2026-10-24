using System.Collections.Concurrent;
using System.Text.Json;
using CampusJob.Application.Abstractions.Caching;
using Microsoft.Extensions.Configuration;
using StackExchange.Redis;

namespace CampusJob.Infrastructure.Caching;

public class RedisCacheService : ICacheService
{
    private readonly IConnectionMultiplexer? _redis;
    private readonly string _instancePrefix;
    private readonly ConcurrentDictionary<string, (string Value, DateTime? Expiration)> _fallbackStore = new();

    public RedisCacheService(IConnectionMultiplexer? redis = null, IConfiguration? configuration = null)
    {
        _redis = redis;
        _instancePrefix = configuration?["Redis:InstanceName"] ?? "cjs:dev:";
    }

    private string BuildKey(string key) =>
        key.StartsWith(_instancePrefix, StringComparison.Ordinal) ? key : $"{_instancePrefix}{key}";

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        var prefixedKey = BuildKey(key);

        if (_redis is { IsConnected: true })
        {
            try
            {
                var db = _redis.GetDatabase();
                var value = await db.StringGetAsync(prefixedKey).ConfigureAwait(false);
                if (value.HasValue)
                {
                    return JsonSerializer.Deserialize<T>(value.ToString());
                }
                return default;
            }
            catch (RedisException)
            {
                // Fall back to in-memory/DB on non-auth cache read failure per SDD III.2.3
            }
        }

        if (_fallbackStore.TryGetValue(prefixedKey, out var entry))
        {
            if (entry.Expiration == null || entry.Expiration > DateTime.UtcNow)
            {
                return JsonSerializer.Deserialize<T>(entry.Value);
            }
            _fallbackStore.TryRemove(prefixedKey, out _);
        }

        return default;
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        var prefixedKey = BuildKey(key);
        var serialized = JsonSerializer.Serialize(value);

        if (_redis is { IsConnected: true })
        {
            try
            {
                var db = _redis.GetDatabase();
                await db.StringSetAsync(prefixedKey, serialized, expiration).ConfigureAwait(false);
                return;
            }
            catch (RedisException)
            {
                // Fall back to in-memory store if Redis is unreachable
            }
        }

        var expiryDate = expiration.HasValue ? DateTime.UtcNow.Add(expiration.Value) : (DateTime?)null;
        _fallbackStore[prefixedKey] = (serialized, expiryDate);
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        var prefixedKey = BuildKey(key);

        if (_redis is { IsConnected: true })
        {
            try
            {
                var db = _redis.GetDatabase();
                await db.KeyDeleteAsync(prefixedKey).ConfigureAwait(false);
            }
            catch (RedisException)
            {
                // Ignore and also clear fallback store
            }
        }

        _fallbackStore.TryRemove(prefixedKey, out _);
    }

    public async Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        var prefixedKey = BuildKey(key);

        if (_redis is { IsConnected: true })
        {
            try
            {
                var db = _redis.GetDatabase();
                return await db.KeyExistsAsync(prefixedKey).ConfigureAwait(false);
            }
            catch (RedisException)
            {
                // Fall back to in-memory store
            }
        }

        if (_fallbackStore.TryGetValue(prefixedKey, out var entry))
        {
            if (entry.Expiration == null || entry.Expiration > DateTime.UtcNow)
                return true;

            _fallbackStore.TryRemove(prefixedKey, out _);
        }

        return false;
    }
}
