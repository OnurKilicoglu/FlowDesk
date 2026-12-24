using FlowDesk.Application.Workspaces;
using FlowDesk.Domain.Workspaces;
using Microsoft.AspNetCore.Mvc;

namespace FlowDesk.API.Workspaces;

[ApiController]
[Route("api/workspaces/{workspaceId:guid}")]
[RequireWorkspaceRole(WorkspaceRole.Member)]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class MembersController(MemberService members) : ControllerBase
{
    /// <summary>Lists the members of a workspace.</summary>
    [HttpGet("members")]
    [ProducesResponseType<List<MemberDto>>(StatusCodes.Status200OK)]
    public Task<List<MemberDto>> List(Guid workspaceId, CancellationToken ct) => members.ListAsync(ct);

    /// <summary>Makes a member an admin or the reverse. Owner only.</summary>
    [HttpPut("members/{userId:guid}/role")]
    [RequireWorkspaceRole(WorkspaceRole.Owner)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeRole(
        Guid workspaceId, Guid userId, ChangeRoleRequest request, CancellationToken ct)
    {
        await members.ChangeRoleAsync(userId, request.Role!.Value, ct);
        return NoContent();
    }

    /// <summary>Removes a member with a lower role, or leaves the workspace when used on oneself.</summary>
    [HttpDelete("members/{userId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Remove(Guid workspaceId, Guid userId, CancellationToken ct)
    {
        await members.RemoveAsync(userId, ct);
        return NoContent();
    }

    /// <summary>Hands the workspace to another member; the previous owner becomes an admin. Owner only.</summary>
    [HttpPost("transfer-ownership")]
    [RequireWorkspaceRole(WorkspaceRole.Owner)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> TransferOwnership(
        Guid workspaceId, TransferOwnershipRequest request, CancellationToken ct)
    {
        await members.TransferOwnershipAsync(request.UserId, ct);
        return NoContent();
    }
}
