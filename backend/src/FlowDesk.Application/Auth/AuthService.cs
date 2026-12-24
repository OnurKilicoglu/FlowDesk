using FlowDesk.Application.Common;
using FlowDesk.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FlowDesk.Application.Auth;

public sealed class AuthService(
    IAppDbContext db,
    IPasswordService passwords,
    ITokenService tokens,
    ILoginThrottle throttle,
    SessionIssuer sessions,
    TimeProvider clock,
    ILogger<AuthService> logger)
{
    public async Task<AuthSession> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var email = User.NormalizeEmail(request.Email);
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
            throw new ConflictException("email_taken", "An account with this email already exists.");

        var now = clock.GetUtcNow();
        var user = User.Register(email, request.FullName, now);
        user.SetPasswordHash(passwords.Hash(user, request.Password));
        user.RecordLogin(now);
        db.Users.Add(user);

        var session = sessions.Start(user);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("User {UserId} registered", user.Id);
        return session;
    }

    public async Task<AuthSession> LoginAsync(LoginRequest request, string clientIp, CancellationToken ct)
    {
        var email = User.NormalizeEmail(request.Email);

        // Count before verifying, so parallel guesses cannot slip past the limit.
        if (await throttle.RegisterAttemptAsync(email, clientIp) is { } retryAfter)
            throw new TooManyAttemptsException(retryAfter);

        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, ct);
        var check = passwords.Verify(user, request.Password);
        if (user is null || check == PasswordCheck.Failed)
        {
            logger.LogWarning("Failed login attempt from {ClientIp}", clientIp);
            throw new UnauthorizedException("invalid_credentials", "Email or password is incorrect.");
        }

        if (check == PasswordCheck.SuccessRehashNeeded)
            user.SetPasswordHash(passwords.Hash(user, request.Password));

        user.RecordLogin(clock.GetUtcNow());
        var session = sessions.Start(user);
        await db.SaveChangesAsync(ct);
        await throttle.ResetAsync(email, clientIp);
        return session;
    }

    public async Task<AuthSession> RefreshAsync(string? rawToken, CancellationToken ct)
    {
        var current = await FindAsync(rawToken, ct) ?? throw SessionExpired();
        var now = clock.GetUtcNow();

        if (current.ConsumedAt is not null)
        {
            await RevokeReusedFamilyAsync(current, now, ct);
            throw SessionExpired();
        }

        if (!current.IsUsable(now))
            throw SessionExpired();

        var raw = tokens.GenerateRefreshToken();
        var next = current.Rotate(tokens.HashRefreshToken(raw), now);
        db.RefreshTokens.Add(next);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request consumed or revoked the token between our read and write.
            await RevokeReusedFamilyAsync(current, now, ct);
            throw SessionExpired();
        }

        return new AuthSession(
            UserDto.From(current.User), tokens.CreateAccessToken(current.User), raw, next.ExpiresAt);
    }

    public async Task LogoutAsync(string? rawToken, CancellationToken ct)
    {
        if (await FindAsync(rawToken, ct) is { } token)
            await RevokeFamilyAsync(token.FamilyId, clock.GetUtcNow(), ct);
    }

    private async Task<RefreshToken?> FindAsync(string? rawToken, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(rawToken))
            return null;

        var hash = tokens.HashRefreshToken(rawToken);
        return await db.RefreshTokens.Include(t => t.User).SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
    }

    private async Task RevokeReusedFamilyAsync(RefreshToken token, DateTimeOffset now, CancellationToken ct)
    {
        logger.LogWarning(
            "Refresh token reuse detected for user {UserId}; revoking session {FamilyId}", token.UserId, token.FamilyId);
        await RevokeFamilyAsync(token.FamilyId, now, ct);
    }

    private Task<int> RevokeFamilyAsync(Guid familyId, DateTimeOffset now, CancellationToken ct) =>
        db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);

    private static UnauthorizedException SessionExpired() =>
        new("session_expired", "Your session has expired. Sign in again.");
}
