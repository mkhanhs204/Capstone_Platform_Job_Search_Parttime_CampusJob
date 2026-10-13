using System.Text.Json;
using CampusJob.Application.Abstractions.Caching;

namespace CampusJob.Infrastructure.Caching;

public class RedisCacheService : ICacheService
{
    // Placeholder implementation for Redis cache service (in production connects to IDistributedCache / IConnectionMultiplexer)
    private readonly Dictionary<string, (string Value, DateTime? Expiration)> _memoryStore = new();

    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        if (_memoryStore.TryGetValue(key, out var entry))
        {
            if (entry.Expiration == null || entry.Expiration > DateTime.UtcNow)
            {
                var deserialized = JsonSerializer.Deserialize<T>(entry.Value);
                return Task.FromResult(deserialized);
            }
            _memoryStore.Remove(key);
        }
        return Task.FromResult<T?>(default);
    }

    public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        var serialized = JsonSerializer.Serialize(value);
        var expiryDate = expiration.HasValue ? DateTime.UtcNow.Add(expiration.Value) : (DateTime?)null;
        _memoryStore[key] = (serialized, expiryDate);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        _memoryStore.Remove(key);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        if (_memoryStore.TryGetValue(key, out var entry))
        {
            if (entry.Expiration == null || entry.Expiration > DateTime.UtcNow)
                return Task.FromResult(true);

            _memoryStore.Remove(key);
        }
        return Task.FromResult(false);
    }
}
