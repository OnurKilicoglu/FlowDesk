using FlowDesk.Domain.Users;

namespace FlowDesk.Application.Auth;

public sealed record RegisterRequest(string Email, string FullName, string Password);

public sealed record LoginRequest(string Email, string Password);

public sealed record UserDto(Guid Id, string Email, string FullName, DateTimeOffset CreatedAt)
{
    public static UserDto From(User user) => new(user.Id, user.Email, user.FullName, user.CreatedAt);
}

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);

/// <summary>
/// Result of a successful authentication. The raw refresh token leaves the server only
/// as an HttpOnly cookie and must never be written to a response body or a log.
/// </summary>
public sealed record AuthSession(
    UserDto User, AccessToken AccessToken, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);
