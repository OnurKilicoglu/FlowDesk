using FlowDesk.API.Workspaces;
using FlowDesk.Application.Common;
using FlowDesk.Application.Projects;
using FlowDesk.Domain.Workspaces;
using Microsoft.AspNetCore.Mvc;

namespace FlowDesk.API.Projects;

[ApiController]
[Route("api/workspaces/{workspaceId:guid}/projects")]
[RequireWorkspaceRole(WorkspaceRole.Member)]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class ProjectsController(ProjectService projects) : ControllerBase
{
    /// <summary>Searches, filters, sorts and pages through projects, including their progress.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<ProjectListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<ProjectListItem>> List(
        Guid workspaceId, [FromQuery] ProjectQuery query, CancellationToken ct) => projects.ListAsync(query, ct);

    /// <summary>Returns a project with its team, task counts and what the caller may do in it.</summary>
    [HttpGet("{projectId:guid}")]
    [ProducesResponseType<ProjectDto>(StatusCodes.Status200OK)]
    public Task<ProjectDto> Get(
        Guid workspaceId, Guid projectId, [FromQuery] DateOnly? today, CancellationToken ct) =>
        projects.GetAsync(projectId, today, ct);

    /// <summary>Creates a project. Admins and the owner.</summary>
    [HttpPost]
    [RequireWorkspaceRole(WorkspaceRole.Admin)]
    [ProducesResponseType<ProjectDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(Guid workspaceId, SaveProjectRequest request, CancellationToken ct)
    {
        var projectId = await projects.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { workspaceId, projectId }, await projects.GetAsync(projectId, null, ct));
    }

    /// <summary>
    /// Replaces a project's details and team. Admins, the owner and the project lead; the lead cannot
    /// appoint another lead. Open tasks of people who leave the team become unassigned.
    /// </summary>
    [HttpPut("{projectId:guid}")]
    [ProducesResponseType<ProjectDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ProjectDto> Update(
        Guid workspaceId, Guid projectId, SaveProjectRequest request, CancellationToken ct)
    {
        await projects.UpdateAsync(projectId, request, ct);
        return await projects.GetAsync(projectId, null, ct);
    }

    /// <summary>Deletes a project. Refused with 409 once it has had tasks. Admins and the owner.</summary>
    [HttpDelete("{projectId:guid}")]
    [RequireWorkspaceRole(WorkspaceRole.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid workspaceId, Guid projectId, CancellationToken ct)
    {
        await projects.DeleteAsync(projectId, ct);
        return NoContent();
    }
}
