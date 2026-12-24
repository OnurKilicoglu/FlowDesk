using FlowDesk.Application.Auth;

namespace FlowDesk.API.Auth;

/// <summary>
/// Carries the refresh token. HttpOnly keeps it from scripts (XSS); SameSite=Strict and
/// the narrow path keep it off cross-site and unrelated requests (CSRF).
/// </summary>
internal static class RefreshTokenCookie
{
    public const string Name = "flowdesk_refresh";

    public static string? ReadRefreshToken(this HttpRequest request) => request.Cookies[Name];

    public static AuthResponse WriteSession(this HttpResponse response, AuthSession session)
    {
        response.Cookies.Append(Name, session.RefreshToken, Options(session.RefreshTokenExpiresAt));
        response.Headers.CacheControl = "no-store";
        return new AuthResponse(session.AccessToken.Value, session.AccessToken.ExpiresAt, session.User);
    }

    public static void ClearSession(this HttpResponse response) => response.Cookies.Delete(Name, Options(null));

    private static CookieOptions Options(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/api/auth",
        Expires = expires,
        IsEssential = true
    };
}

public sealed record AuthResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt, UserDto User);
