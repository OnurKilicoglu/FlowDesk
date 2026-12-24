using FlowDesk.Application.Common;
using FlowDesk.Domain.Users;

namespace FlowDesk.Application.Auth;

/// <summary>Starts a new session (refresh token family). The caller saves the changes.</summary>
public sealed class SessionIssuer(IAppDbContext db, ITokenService tokens, TimeProvider clock)
{
    public AuthSession Start(User user)
    {
        var raw = tokens.GenerateRefreshToken();
        var token = RefreshToken.StartFamily(
            user.Id, tokens.HashRefreshToken(raw), clock.GetUtcNow(), tokens.RefreshTokenLifetime);
        db.RefreshTokens.Add(token);
        return new AuthSession(UserDto.From(user), tokens.CreateAccessToken(user), raw, token.ExpiresAt);
    }
}
