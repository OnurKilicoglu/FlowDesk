using FlowDesk.API.Common;
using FlowDesk.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FlowDesk.API.Auth;

[ApiController]
[AllowAnonymous]
[RejectCrossOrigin]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AuthController(AuthService auth) : ControllerBase
{
    /// <summary>Creates an account and signs it in.</summary>
    [HttpPost("register")]
    [EnableRateLimiting(RateLimiting.Credentials)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken ct) =>
        Created("/api/me", Response.WriteSession(await auth.RegisterAsync(request, ct)));

    /// <summary>Signs in with email and password.</summary>
    [HttpPost("login")]
    [EnableRateLimiting(RateLimiting.Credentials)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<AuthResponse> Login(LoginRequest request, CancellationToken ct) =>
        Response.WriteSession(await auth.LoginAsync(request, HttpContext.ClientIp(), ct));

    /// <summary>Exchanges the refresh cookie for a new access token and a new refresh cookie.</summary>
    [HttpPost("refresh")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<AuthResponse> Refresh(CancellationToken ct) =>
        Response.WriteSession(await auth.RefreshAsync(Request.ReadRefreshToken(), ct));

    /// <summary>Revokes the current session.</summary>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await auth.LogoutAsync(Request.ReadRefreshToken(), ct);
        Response.ClearSession();
        return NoContent();
    }
}
