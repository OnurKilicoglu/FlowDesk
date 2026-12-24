using FlowDesk.Application.Auth;
using FlowDesk.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace FlowDesk.Infrastructure.Auth;

/// <summary>PBKDF2-HMAC-SHA512 with a random salt per password, via ASP.NET Core Identity's hasher.</summary>
public sealed class PasswordService : IPasswordService
{
    // OWASP's recommended minimum for PBKDF2-HMAC-SHA512.
    private const int Iterations = 210_000;

    private readonly PasswordHasher<User> _hasher =
        new(Options.Create(new PasswordHasherOptions { IterationCount = Iterations }));
    private readonly string _decoyHash;

    public PasswordService() => _decoyHash = _hasher.HashPassword(null!, Guid.NewGuid().ToString());

    public string Hash(User user, string password) => _hasher.HashPassword(user, password);

    public PasswordCheck Verify(User? user, string password)
    {
        var result = _hasher.VerifyHashedPassword(user!, user?.PasswordHash ?? _decoyHash, password);
        return (user, result) switch
        {
            (null, _) or (_, PasswordVerificationResult.Failed) => PasswordCheck.Failed,
            (_, PasswordVerificationResult.SuccessRehashNeeded) => PasswordCheck.SuccessRehashNeeded,
            _ => PasswordCheck.Success
        };
    }
}
