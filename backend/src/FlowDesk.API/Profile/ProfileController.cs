using FlowDesk.API.Auth;
using FlowDesk.API.Common;
using FlowDesk.Application.Auth;
using FlowDesk.Application.Profile;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FlowDesk.API.Profile;

[ApiController]
[Route("api/me")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class ProfileController(ProfileService profile) : ControllerBase
{
    /// <summary>Returns the signed-in user.</summary>
    [HttpGet]
    public Task<UserDto> Get(CancellationToken ct) => profile.GetAsync(ct);

    /// <summary>Updates the signed-in user's profile.</summary>
    [HttpPut]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<UserDto> Update(UpdateProfileRequest request, CancellationToken ct) => profile.UpdateAsync(request, ct);

    /// <summary>Changes the password and signs out all other devices.</summary>
    [HttpPut("password")]
    [EnableRateLimiting(RateLimiting.Credentials)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<AuthResponse> ChangePassword(ChangePasswordRequest request, CancellationToken ct) =>
        Response.WriteSession(await profile.ChangePasswordAsync(request, ct));
}
