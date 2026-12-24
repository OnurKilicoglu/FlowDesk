using FlowDesk.API.Workspaces;
using FlowDesk.Application.Tasks;
using FlowDesk.Domain.Workspaces;
using Microsoft.AspNetCore.Mvc;

namespace FlowDesk.API.Tasks;

/// <summary>Everyone in the workspace can read tasks. Admins, the owner and the project lead manage them; team members add, comment, and move their own.</summary>
[ApiController]
[Route("api/workspaces/{workspaceId:guid}")]
[RequireWorkspaceRole(WorkspaceRole.Member)]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class TasksController(TaskService tasks) : ControllerBase
{
    /// <summary>Lists the tasks of a project in board order.</summary>
    [HttpGet("projects/{projectId:guid}/tasks")]
    [ProducesResponseType<List<TaskDto>>(StatusCodes.Status200OK)]
    public Task<List<TaskDto>> List(
        Guid workspaceId, Guid projectId, [FromQuery] bool archived, CancellationToken ct) =>
        tasks.ListAsync(projectId, archived, ct);

    /// <summary>Lists the caller's open tasks and those they completed in the last 30 days.</summary>
    [HttpGet("my-tasks")]
    [ProducesResponseType<List<TaskDto>>(StatusCodes.Status200OK)]
    public Task<List<TaskDto>> Mine(Guid workspaceId, CancellationToken ct) => tasks.ListMineAsync(ct);

    /// <summary>Returns a task with its comments.</summary>
    [HttpGet("tasks/{taskId:guid}")]
    [ProducesResponseType<TaskDetailDto>(StatusCodes.Status200OK)]
    public Task<TaskDetailDto> Get(Guid workspaceId, Guid taskId, CancellationToken ct) => tasks.GetAsync(taskId, ct);

    /// <summary>
    /// Adds a task at the bottom of its column. Team members can add only unassigned tasks with the
    /// status ToDo; anything else is refused with 403.
    /// </summary>
    [HttpPost("projects/{projectId:guid}/tasks")]
    [ProducesResponseType<TaskDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        Guid workspaceId, Guid projectId, CreateTaskRequest request, CancellationToken ct)
    {
        var task = await tasks.CreateAsync(projectId, request, ct);
        return CreatedAtAction(nameof(Get), new { workspaceId, taskId = task.Id }, task);
    }

    /// <summary>
    /// Replaces the details of a task. Admins, the owner and the project lead. Refused with 409 when it
    /// changed since <c>version</c>.
    /// </summary>
    [HttpPut("tasks/{taskId:guid}")]
    [ProducesResponseType<TaskDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<TaskDto> Update(Guid workspaceId, Guid taskId, UpdateTaskRequest request, CancellationToken ct) =>
        tasks.UpdateAsync(taskId, request, ct);

    /// <summary>
    /// Changes a task's status and place on the board. Team members can move only tasks assigned to them.
    /// Refused with 409 when the board changed meanwhile.
    /// </summary>
    [HttpPost("tasks/{taskId:guid}/move")]
    [ProducesResponseType<TaskDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<TaskDto> Move(Guid workspaceId, Guid taskId, MoveTaskRequest request, CancellationToken ct) =>
        tasks.MoveAsync(taskId, request, ct);

    /// <summary>Takes a task off the board. Admins, the owner and the project lead.</summary>
    [HttpPost("tasks/{taskId:guid}/archive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Archive(Guid workspaceId, Guid taskId, CancellationToken ct)
    {
        await tasks.SetArchivedAsync(taskId, true, ct);
        return NoContent();
    }

    /// <summary>Puts an archived task back on the board.</summary>
    [HttpPost("tasks/{taskId:guid}/restore")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Restore(Guid workspaceId, Guid taskId, CancellationToken ct)
    {
        await tasks.SetArchivedAsync(taskId, false, ct);
        return NoContent();
    }

    /// <summary>Comments on a task.</summary>
    [HttpPost("tasks/{taskId:guid}/comments")]
    [ProducesResponseType<CommentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Comment(
        Guid workspaceId, Guid taskId, AddCommentRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await tasks.AddCommentAsync(taskId, request, ct));
}
