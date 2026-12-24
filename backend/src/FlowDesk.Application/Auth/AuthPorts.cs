using FlowDesk.Domain.Users;

namespace FlowDesk.Application.Auth;

public interface IPasswordService
{
    string Hash(User user, string password);

    /// <summary>Verifies a password. A null user costs the same time, hiding whether the account exists.</summary>
    PasswordCheck Verify(User? user, string password);
}

public enum PasswordCheck
{
    Failed,
    Success,
    SuccessRehashNeeded
}

public interface ITokenService
{
    AccessToken CreateAccessToken(User user);
    /// <summary>A random URL-safe secret. Only its hash may be stored.</summary>
    string GenerateSecret();
    string HashSecret(string secret);
    TimeSpan RefreshTokenLifetime { get; }
}

public interface ILoginThrottle
{
    /// <summary>Counts an attempt; returns the remaining wait when the limit is exceeded.</summary>
    Task<TimeSpan?> RegisterAttemptAsync(string email, string clientIp);
    Task ResetAsync(string email, string clientIp);
}
