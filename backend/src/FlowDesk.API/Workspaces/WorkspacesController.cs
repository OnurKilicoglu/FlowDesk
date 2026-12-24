using FlowDesk.Application.Workspaces;
using FlowDesk.Domain.Workspaces;
using Microsoft.AspNetCore.Mvc;

namespace FlowDesk.API.Workspaces;

[ApiController]
[Route("api/workspaces")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class WorkspacesController(WorkspaceService workspaces) : ControllerBase
{
    /// <summary>Lists the workspaces the signed-in user belongs to.</summary>
    [HttpGet]
    public Task<List<WorkspaceDto>> List(CancellationToken ct) => workspaces.ListMineAsync(ct);

    /// <summary>Creates a workspace owned by the signed-in user.</summary>
    [HttpPost]
    [ProducesResponseType<WorkspaceDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(SaveWorkspaceRequest request, CancellationToken ct)
    {
        var workspace = await workspaces.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { workspaceId = workspace.Id }, workspace);
    }

    /// <summary>Returns a workspace and the caller's role in it.</summary>
    [HttpGet("{workspaceId:guid}")]
    [RequireWorkspaceRole(WorkspaceRole.Member)]
    [ProducesResponseType<WorkspaceDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<WorkspaceDto> Get(Guid workspaceId, CancellationToken ct) => workspaces.GetAsync(ct);

    /// <summary>Renames a workspace. Owner only.</summary>
    [HttpPut("{workspaceId:guid}")]
    [RequireWorkspaceRole(WorkspaceRole.Owner)]
    [ProducesResponseType<WorkspaceDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<WorkspaceDto> Rename(Guid workspaceId, SaveWorkspaceRequest request, CancellationToken ct) =>
        workspaces.RenameAsync(request, ct);
}
