using FlowDesk.API.Workspaces;
using FlowDesk.Application.Activity;
using FlowDesk.Application.Common;
using FlowDesk.Domain.Workspaces;
using Microsoft.AspNetCore.Mvc;

namespace FlowDesk.API.Activity;

[ApiController]
[Route("api/workspaces/{workspaceId:guid}/activity")]
[RequireWorkspaceRole(WorkspaceRole.Member)]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class ActivityController(ActivityService activity) : ControllerBase
{
    /// <summary>
    /// Searches the history, newest first. Members see customers, projects and tasks; entries about
    /// members, invitations and the workspace are for admins and the owner.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<ActivityDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<ActivityDto>> List(
        Guid workspaceId, [FromQuery] ActivityQuery query, CancellationToken ct) => activity.ListAsync(query, ct);
}
