using System.Collections.Concurrent;
using System.Text.Json;
using FlowDesk.Application.Common;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace FlowDesk.Infrastructure.Caching;

/// <summary>
/// Entries carry the workspace's version in their key and a change increments that version, so
/// old entries are never read again and simply expire. A slow reader cannot do harm either: what
/// it computed before a change is stored under the old version.
/// </summary>
public sealed class RedisWorkspaceCache(IConnectionMultiplexer redis, ILogger<RedisWorkspaceCache> logger) : IWorkspaceCache
{
    // Bounds staleness for what no version covers: midnight, and people renaming themselves.
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // Invalidations Redis missed while it was away; they are made up for before it is trusted again.
    private readonly ConcurrentDictionary<Guid, byte> _missed = new();

    public async Task<T> GetOrCreateAsync<T>(Guid workspaceId, string key, Func<Task<T>> create)
    {
        string? entry = null;
        try
        {
            if (_missed.ContainsKey(workspaceId))
                await IncrementAsync(workspaceId);
            var version = await redis.GetDatabase().StringGetAsync(VersionKey(workspaceId));
            entry = $"workspace:{workspaceId}:{(long?)version ?? 0}:{key}";
            var cached = await redis.GetDatabase().StringGetAsync(entry);
            if (cached.HasValue)
                return JsonSerializer.Deserialize<T>((string)cached!, Json)!;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogWarning("Cache unavailable, computing the value: {Reason}", ex.GetType().Name);
            return await create();
        }

        var value = await create();
        try
        {
            await redis.GetDatabase().StringSetAsync(entry, JsonSerializer.Serialize(value, Json), Lifetime);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogWarning("Cache unavailable, value not stored: {Reason}", ex.GetType().Name);
        }

        return value;
    }

    public async Task InvalidateAsync(Guid workspaceId)
    {
        _missed[workspaceId] = 0;
        try
        {
            await IncrementAsync(workspaceId);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogWarning("Cache unavailable, invalidation postponed: {Reason}", ex.GetType().Name);
        }
    }

    private async Task IncrementAsync(Guid workspaceId)
    {
        await redis.GetDatabase().StringIncrementAsync(VersionKey(workspaceId));
        _missed.TryRemove(workspaceId, out _);
    }

    private static string VersionKey(Guid workspaceId) => $"workspace:{workspaceId}:version";
}
