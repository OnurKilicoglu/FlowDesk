using System.Linq.Expressions;
using FlowDesk.Application.Common;
using FlowDesk.Application.Projects;
using FlowDesk.Domain.Projects;
using FlowDesk.Domain.Tasks;
using Microsoft.EntityFrameworkCore;

namespace FlowDesk.Application.Tasks;

public sealed class TaskService(IAppDbContext db, ITenantContext tenant, ICurrentUser currentUser, TimeProvider clock)
{
    private static readonly TimeSpan RecentlyDone = TimeSpan.FromDays(30);

    private sealed record Access(bool IsLead, bool IsOnTeam);

    /// <summary>All tasks of a project in board order.</summary>
    public async Task<List<TaskDto>> ListAsync(Guid projectId, bool archived, CancellationToken ct)
    {
        await LoadAccessAsync(projectId, ct);
        return await db.Tasks.Where(t => t.ProjectId == projectId && (t.ArchivedAt != null) == archived)
            .OrderBy(t => t.Position).ThenBy(t => t.Id).Select(ToDto).ToListAsync(ct);
    }

    /// <summary>Open tasks assigned to the caller, plus those completed in the last 30 days.</summary>
    public Task<List<TaskDto>> ListMineAsync(CancellationToken ct)
    {
        var since = clock.GetUtcNow() - RecentlyDone;
        return db.Tasks.Where(t => t.AssigneeId == currentUser.Id && t.ArchivedAt == null
                                   && (t.Status != TaskItemStatus.Done || t.CompletedAt >= since))
            .OrderBy(t => t.DueDate == null).ThenBy(t => t.DueDate).ThenBy(t => t.CreatedAt)
            .Select(ToDto).ToListAsync(ct);
    }

    public async Task<TaskDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var task = await db.Tasks.AsNoTracking().Include(t => t.CreatedBy)
            .SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw NotFound();
        var access = await LoadAccessAsync(task.ProjectId, ct);
        var role = tenant.RequireRole();
        var canEdit = task.ArchivedAt is null && ProjectPolicy.CanContribute(role, access.IsOnTeam);
        return new TaskDetailDto(
            await db.Tasks.Where(t => t.Id == id).Select(ToDto).SingleAsync(ct),
            task.Description, new PersonDto(task.CreatedById, task.CreatedBy.FullName), task.CreatedAt, task.ArchivedAt,
            await db.ProjectMembers.Where(m => m.ProjectId == task.ProjectId).OrderBy(m => m.Member.User.FullName)
                .Select(m => new PersonDto(m.UserId, m.Member.User.FullName)).ToListAsync(ct),
            await db.TaskComments.Where(c => c.TaskId == id).OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
                .Select(c => new CommentDto(c.Id, new PersonDto(c.AuthorId, c.Author.FullName), c.Body, c.CreatedAt))
                .ToListAsync(ct),
            new TaskPermissions(canEdit, ProjectPolicy.CanArchiveTask(
                role, access.IsLead, access.IsOnTeam, task.CreatedById == currentUser.Id)));
    }

    public async Task<TaskDto> CreateAsync(Guid projectId, CreateTaskRequest request, CancellationToken ct)
    {
        await RequireContributorAsync(projectId, ct);
        await RequireOnTeamAsync(projectId, request.AssigneeId, ct);

        var now = clock.GetUtcNow();
        var status = request.Status ?? TaskItemStatus.ToDo;
        var task = new TaskItem(tenant.RequireWorkspaceId(), projectId, request.Title, currentUser.Id,
            request.AssigneeId, request.Priority!.Value, request.DueDate, now);
        task.Update(ToDetails(request), now);

        await db.InTransactionAsync(async () =>
        {
            await db.LockProjectAsync(projectId, ct);
            var last = await Column(projectId, status).MaxAsync(t => (decimal?)t.Position, ct);
            task.MoveTo(status, TaskOrdering.Between(last, null)!.Value, now);
            db.Tasks.Add(task);
            await db.SaveChangesAsync(ct);
        }, ct);
        return await ReadAsync(task.Id, ct);
    }

    public async Task<TaskDto> UpdateAsync(Guid id, UpdateTaskRequest request, CancellationToken ct)
    {
        var task = await FindForEditAsync(id, ct);
        RequireVersion(task, request.Version!.Value);
        if (request.AssigneeId != task.AssigneeId)
            await RequireOnTeamAsync(task.ProjectId, request.AssigneeId, ct);

        task.Update(ToDetails(request), clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await ReadAsync(id, ct);
    }

    /// <summary>
    /// Moves a card. The project lock lets concurrent moves queue up, so each one sees the order
    /// the previous one left behind; the version stops a move that was based on an outdated card.
    /// </summary>
    public async Task<TaskDto> MoveAsync(Guid id, MoveTaskRequest request, CancellationToken ct)
    {
        var projectId = await db.Tasks.Where(t => t.Id == id).Select(t => (Guid?)t.ProjectId).SingleOrDefaultAsync(ct)
            ?? throw NotFound();
        await db.InTransactionAsync(async () =>
        {
            await db.LockProjectAsync(projectId, ct);
            var task = await FindForEditAsync(id, ct);
            RequireVersion(task, request.Version!.Value);

            var status = request.Status!.Value;
            var column = await Column(projectId, status).Where(t => t.Id != id)
                .OrderBy(t => t.Position).ThenBy(t => t.Id).ToListAsync(ct);
            var index = 0;
            if (request.AfterTaskId is { } afterId)
            {
                index = column.FindIndex(t => t.Id == afterId) + 1;
                if (index == 0)
                    throw ChangedMeanwhile(); // The card it was dropped below has moved elsewhere.
            }

            var position = TaskOrdering.Between(
                index > 0 ? column[index - 1].Position : null,
                index < column.Count ? column[index].Position : null);
            if (position is null)
            {
                for (var i = 0; i < column.Count; i++)
                    column[i].Reposition((i < index ? i + 1 : i + 2) * TaskOrdering.Step);
                position = (index + 1) * TaskOrdering.Step;
            }

            task.MoveTo(status, position.Value, clock.GetUtcNow());
            await db.SaveChangesAsync(ct);
        }, ct);
        return await ReadAsync(id, ct);
    }

    public async Task SetArchivedAsync(Guid id, bool archived, CancellationToken ct)
    {
        var task = await db.Tasks.SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw NotFound();
        var access = await LoadAccessAsync(task.ProjectId, ct);
        if (!ProjectPolicy.CanArchiveTask(
                tenant.RequireRole(), access.IsLead, access.IsOnTeam, task.CreatedById == currentUser.Id))
            throw Forbidden();

        if (archived)
            task.Archive(clock.GetUtcNow());
        else
            task.Restore();
        await db.SaveChangesAsync(ct);
    }

    public async Task<CommentDto> AddCommentAsync(Guid id, AddCommentRequest request, CancellationToken ct)
    {
        var task = await FindForEditAsync(id, ct);
        var comment = new TaskComment(task.WorkspaceId, id, currentUser.Id, request.Body, clock.GetUtcNow());
        db.TaskComments.Add(comment);
        await db.SaveChangesAsync(ct);
        var author = await db.Users.Where(u => u.Id == currentUser.Id).Select(u => u.FullName).SingleAsync(ct);
        return new CommentDto(comment.Id, new PersonDto(currentUser.Id, author), comment.Body, comment.CreatedAt);
    }

    private IQueryable<TaskItem> Column(Guid projectId, TaskItemStatus status) =>
        db.Tasks.Where(t => t.ProjectId == projectId && t.Status == status && t.ArchivedAt == null);

    private async Task<Access> LoadAccessAsync(Guid projectId, CancellationToken ct) =>
        await db.Projects.Where(p => p.Id == projectId)
            .Select(p => new Access(p.OwnerId == currentUser.Id, p.Team.Any(m => m.UserId == currentUser.Id)))
            .SingleOrDefaultAsync(ct) ?? throw ProjectService.NotFound();

    private async Task RequireContributorAsync(Guid projectId, CancellationToken ct)
    {
        if (!ProjectPolicy.CanContribute(tenant.RequireRole(), (await LoadAccessAsync(projectId, ct)).IsOnTeam))
            throw Forbidden();
    }

    private async Task<TaskItem> FindForEditAsync(Guid id, CancellationToken ct)
    {
        var task = await db.Tasks.SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw NotFound();
        await RequireContributorAsync(task.ProjectId, ct);
        if (task.ArchivedAt is not null)
            throw new ConflictException("task_archived", "This task is archived. Restore it first.");
        return task;
    }

    private async Task RequireOnTeamAsync(Guid projectId, Guid? assigneeId, CancellationToken ct)
    {
        if (assigneeId is not null
            && !await db.ProjectMembers.AnyAsync(m => m.ProjectId == projectId && m.UserId == assigneeId, ct))
            throw FieldError.For(nameof(ITaskFields.AssigneeId), "Choose someone from the project team.");
    }

    private Task<TaskDto> ReadAsync(Guid id, CancellationToken ct) =>
        db.Tasks.Where(t => t.Id == id).Select(ToDto).SingleAsync(ct);

    private static void RequireVersion(TaskItem task, uint version)
    {
        if (task.Version != version)
            throw ChangedMeanwhile();
    }

    private static TaskDetails ToDetails(ITaskFields f) =>
        new(f.Title, f.Description, f.AssigneeId, f.Priority!.Value, f.StartDate, f.DueDate, f.Labels?.ToArray() ?? []);

    private Expression<Func<TaskItem, TaskDto>> ToDto => t => new TaskDto(
        t.Id, t.ProjectId, t.Project.Name, t.Title, t.Status, t.Priority,
        t.AssigneeId == null ? null : new PersonDto(t.AssigneeId.Value, t.Assignee!.User.FullName),
        t.StartDate, t.DueDate, t.Labels, db.TaskComments.Count(c => c.TaskId == t.Id), t.CompletedAt, t.Version);

    private static NotFoundException NotFound() => new("task_not_found", "This task does not exist.");

    private static ForbiddenException Forbidden() => new("forbidden", "Your role does not allow this.");

    private static ConflictException ChangedMeanwhile() =>
        new("changed_meanwhile", "This was changed by someone else at the same time. Reload and try again.");
}
