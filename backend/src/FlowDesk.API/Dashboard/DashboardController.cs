using FlowDesk.API.Workspaces;
using FlowDesk.Application.Dashboard;
using FlowDesk.Domain.Workspaces;
using Microsoft.AspNetCore.Mvc;

namespace FlowDesk.API.Dashboard;

[ApiController]
[Route("api/workspaces/{workspaceId:guid}/dashboard")]
[RequireWorkspaceRole(WorkspaceRole.Member)]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class DashboardController(DashboardService dashboard) : ControllerBase
{
    /// <summary>
    /// Returns the workspace's figures. Totals describe the present; completed and created counts
    /// cover the last 7, 30 or 90 days.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<DashboardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<DashboardDto> Get(Guid workspaceId, [FromQuery] DashboardQuery query, CancellationToken ct) =>
        dashboard.GetAsync(query, ct);
}
