using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FlowDesk.API.Common;

internal sealed class RateLimitOptions
{
    public const string Section = "RateLimiting";

    /// <summary>Requests per minute and client address to endpoints that accept a password.</summary>
    public int CredentialsPerMinute { get; init; } = 20;

    /// <summary>Requests per minute and user (or address when anonymous) across the API.</summary>
    public int GlobalPerMinute { get; init; } = 600;
}

internal static class RateLimiting
{
    public const string Credentials = "credentials";

    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddOptions<RateLimitOptions>().BindConfiguration(RateLimitOptions.Section);
        return services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                PerMinute(http.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? http.ClientIp(),
                    Options(http).GlobalPerMinute));
            limiter.AddPolicy(Credentials, http =>
                PerMinute(http.ClientIp(), Options(http).CredentialsPerMinute));
            limiter.OnRejected = async (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                await context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>()
                    .TryWriteAsync(new ProblemDetailsContext
                    {
                        HttpContext = context.HttpContext,
                        ProblemDetails = new ProblemDetails
                        {
                            Status = StatusCodes.Status429TooManyRequests,
                            Detail = "Too many requests. Try again shortly.",
                            Extensions = { ["code"] = "rate_limited" }
                        }
                    });
            };
        });
    }

    public static string ClientIp(this HttpContext http) =>
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static RateLimitOptions Options(HttpContext http) =>
        http.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;

    private static RateLimitPartition<string> PerMinute(string key, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permits,
            Window = TimeSpan.FromMinutes(1)
        });
}
