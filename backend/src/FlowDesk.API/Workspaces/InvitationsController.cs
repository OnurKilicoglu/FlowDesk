using FlowDesk.Application.Workspaces;
using FlowDesk.Domain.Workspaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FlowDesk.API.Workspaces;

/// <summary>Managing the invitations of a workspace. Admins and the owner only.</summary>
[ApiController]
[Route("api/workspaces/{workspaceId:guid}/invitations")]
[RequireWorkspaceRole(WorkspaceRole.Admin)]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class InvitationsController(InvitationService invitations) : ControllerBase
{
    /// <summary>Lists the most recent invitations with their status.</summary>
    [HttpGet]
    [ProducesResponseType<List<InvitationDto>>(StatusCodes.Status200OK)]
    public Task<List<InvitationDto>> List(Guid workspaceId, CancellationToken ct) => invitations.ListAsync(ct);

    /// <summary>Creates an invitation. The token is shown only in this response.</summary>
    [HttpPost]
    [ProducesResponseType<CreatedInvitationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(Guid workspaceId, InviteRequest request, CancellationToken ct)
    {
        var created = await invitations.CreateAsync(request, ct);
        Response.Headers.CacheControl = "no-store";
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>Withdraws an invitation, so its link stops working.</summary>
    [HttpDelete("{invitationId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Revoke(Guid workspaceId, Guid invitationId, CancellationToken ct)
    {
        await invitations.RevokeAsync(invitationId, ct);
        return NoContent();
    }
}

/// <summary>
/// Using an invitation. The token travels in the body because URLs end up in logs.
/// </summary>
[ApiController]
[Route("api/invitations")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status410Gone)]
public sealed class InvitationTokensController(InvitationService invitations) : ControllerBase
{
    /// <summary>Shows what an invitation is for. Works without an account.</summary>
    [HttpPost("preview")]
    [AllowAnonymous]
    [ProducesResponseType<InvitationPreviewDto>(StatusCodes.Status200OK)]
    public Task<InvitationPreviewDto> Preview(InvitationTokenRequest request, CancellationToken ct) =>
        invitations.PreviewAsync(request.Token, ct);

    /// <summary>Joins the workspace. The signed-in user's email must match the invitation.</summary>
    [HttpPost("accept")]
    [ProducesResponseType<WorkspaceDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<WorkspaceDto> Accept(InvitationTokenRequest request, CancellationToken ct) =>
        invitations.AcceptAsync(request.Token, ct);
}
