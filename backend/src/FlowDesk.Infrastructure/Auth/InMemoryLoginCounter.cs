using Microsoft.Extensions.Caching.Memory;

namespace FlowDesk.Infrastructure.Auth;

/// <summary>
/// Fixed-window counter inside this process. It stands in while Redis is unreachable, so an
/// outage weakens the limit (counts are per instance and lost on restart) but never removes it.
/// </summary>
public sealed class InMemoryLoginCounter(TimeProvider clock) : IDisposable
{
    private sealed class Entry(DateTimeOffset endsAt)
    {
        public DateTimeOffset EndsAt { get; } = endsAt;
        public int Count { get; set; }
    }

    // Bounded, so guessing with random addresses cannot exhaust memory.
    private readonly MemoryCache _entries = new(new MemoryCacheOptions { SizeLimit = 100_000 });
    private readonly Lock _lock = new();

    public TimeSpan? Register(string key, int limit, TimeSpan window)
    {
        var now = clock.GetUtcNow();
        lock (_lock)
        {
            if (!_entries.TryGetValue(key, out Entry? entry) || entry!.EndsAt <= now)
            {
                entry = new Entry(now + window);
                _entries.Set(key, entry, new MemoryCacheEntryOptions
                {
                    Size = 1,
                    AbsoluteExpirationRelativeToNow = window
                });
            }

            return ++entry.Count > limit ? entry.EndsAt - now : null;
        }
    }

    public void Reset(string key) => _entries.Remove(key);

    public void Dispose() => _entries.Dispose();
}
