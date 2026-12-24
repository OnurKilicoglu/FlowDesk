using System.Security.Cryptography;
using System.Text;
using FlowDesk.Application.Auth;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace FlowDesk.Infrastructure.Auth;

/// <summary>
/// Limits failed logins per account and client address. Keying on both means an attacker
/// cannot lock the real owner out from elsewhere. Redis keeps the count shared between
/// API instances and expires it on its own.
/// </summary>
public sealed class RedisLoginThrottle(IConnectionMultiplexer redis, ILogger<RedisLoginThrottle> logger) : ILoginThrottle
{
    public const int MaxAttempts = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    // Atomic, so a crash between the two commands cannot leave a counter without an expiry.
    private const string IncrementScript = """
        local count = redis.call('INCR', KEYS[1])
        if count == 1 then redis.call('EXPIRE', KEYS[1], ARGV[1]) end
        return { count, redis.call('TTL', KEYS[1]) }
        """;

    public async Task<TimeSpan?> RegisterAttemptAsync(string email, string clientIp)
    {
        try
        {
            var result = (long[])(await redis.GetDatabase().ScriptEvaluateAsync(
                IncrementScript, [Key(email, clientIp)], [(long)Window.TotalSeconds]))!;
            return result[0] > MaxAttempts ? TimeSpan.FromSeconds(Math.Max(1, result[1])) : null;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            // Fail open: a cache outage must not block every login. The per-IP limiter still applies.
            logger.LogWarning(ex, "Login throttle unavailable");
            return null;
        }
    }

    public async Task ResetAsync(string email, string clientIp)
    {
        try
        {
            await redis.GetDatabase().KeyDeleteAsync(Key(email, clientIp));
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogWarning(ex, "Login throttle unavailable");
        }
    }

    // Hashed so that no email address or IP is stored in Redis.
    private static RedisKey Key(string email, string clientIp) =>
        "login-attempts:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{email}|{clientIp}")));
}
