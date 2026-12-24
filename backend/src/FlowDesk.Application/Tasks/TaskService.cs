using System.Linq.Expressions;
using FlowDesk.Application.Activity;
using FlowDesk.Application.Common;
using FlowDesk.Application.Projects;
using FlowDesk.Application.Realtime;
using FlowDesk.Domain.Auditing;
using FlowDesk.Domain.Notifications;
using FlowDesk.Domain.Projects;
using FlowDesk.Domain.Tasks;
using Microsoft.EntityFrameworkCore;

namespace FlowDesk.Application.Tasks;

public sealed class TaskService(
    IAppDbContext db, ITenantContext tenant, ICurrentUser currentUser, ActivityRecorder activity, TimeProvider clock)
{
    private static readonly TimeSpan RecentlyDone = TimeSpan.FromDays(30);

    private sealed record Access(bool IsLead, bool IsOnTeam);

    private enum TaskAction
    {
        Edit,
        Move,
        Comment,
        Archive
    }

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
        bool May(TaskAction action) => IsAllowed(action, task, access);
        var isCurrent = task.ArchivedAt is null;
        return new TaskDetailDto(
            await db.Tasks.Where(t => t.Id == id).Select(ToDto).SingleAsync(ct),
            task.Description, new PersonDto(task.CreatedById, task.CreatedBy.FullName), task.CreatedAt, task.ArchivedAt,
            await db.ProjectMembers.Where(m => m.ProjectId == task.ProjectId).OrderBy(m => m.Member.User.FullName)
                .Select(m => new PersonDto(m.UserId, m.Member.User.FullName)).ToListAsync(ct),
            await db.TaskComments.Where(c => c.TaskId == id).OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
                .Select(c => new CommentDto(c.Id, new PersonDto(c.AuthorId, c.Author.FullName), c.Body, c.CreatedAt))
                .ToListAsync(ct),
            new TaskPermissions(isCurrent && May(TaskAction.Edit), isCurrent && May(TaskAction.Move),
                isCurrent && May(TaskAction.Comment), May(TaskAction.Archive)));
    }

    public async Task<TaskDto> CreateAsync(Guid projectId, CreateTaskRequest request, CancellationToken ct)
    {
        var status = request.Status ?? TaskItemStatus.ToDo;
        var access = await LoadAccessAsync(projectId, ct);
        if (!ProjectPolicy.CanContribute(tenant.RequireRole(), access.IsOnTeam))
            throw Forbidden();
        if ((request.AssigneeId is not null || status != TaskItemStatus.ToDo)
            && !ProjectPolicy.CanManageTasks(tenant.RequireRole(), access.IsLead))
            throw new ForbiddenException("forbidden", "Your role can only add unassigned tasks to the first column.");
        await RequireOnTeamAsync(projectId, request.AssigneeId, ct);

        var now = clock.GetUtcNow();
        var task = new TaskItem(tenant.RequireWorkspaceId(), projectId, request.Title, currentUser.Id,
            request.AssigneeId, request.Priority!.Value, request.DueDate, now);
        task.Update(ToDetails(request), now);

        await db.InTransactionAsync(async () =>
        {
            await db.LockProjectAsync(projectId, ct);
            var last = await Column(projectId, status).MaxAsync(t => (decimal?)t.Position, ct);
            task.MoveTo(status, TaskOrdering.Between(last, null)!.Value, now);
            db.Tasks.Add(task);
            Record("task.created", task);
            activity.NotifyAboutTask(NotificationType.TaskAssigned, task, [task.AssigneeId]);
            await db.SaveChangesAsync(ct);
        }, ct);
        return await ReadAsync(task.Id, ct);
    }

    public async Task<TaskDto> UpdateAsync(Guid id, UpdateTaskRequest request, CancellationToken ct)
    {
        // The whole request needs one right, so no mix of fields can slip a change past it.
        var task = await FindForAsync(TaskAction.Edit, id, ct);
        RequireVersion(task, request.Version!.Value);
        if (request.AssigneeId != task.AssigneeId)
            await RequireOnTeamAsync(task.ProjectId, request.AssigneeId, ct);

        var before = (task.Title, task.Priority, task.StartDate, task.DueDate, task.AssigneeId, task.Description,
            Labels: string.Join(", ", task.Labels));
        task.Update(ToDetails(request), clock.GetUtcNow());

        var reassigned = before.AssigneeId != task.AssigneeId;
        var people = !reassigned ? [] : await db.Users
            .Where(u => u.Id == before.AssigneeId || u.Id == task.AssigneeId).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        var changes = new ChangeSet()
            .Add("Title", before.Title, task.Title)
            .Add("Assignee", NameOf(before.AssigneeId), NameOf(task.AssigneeId))
            .Add("Priority", before.Priority, task.Priority)
            .Add("StartDate", before.StartDate, task.StartDate)
            .Add("DueDate", before.DueDate, task.DueDate)
            .Add("Labels", before.Labels, string.Join(", ", task.Labels))
            .AddHidden("Description", before.Description, task.Description);
        if (!changes.IsEmpty || reassigned)
            Record(reassigned ? "task.assigned" : "task.updated", task, changes);
        if (reassigned)
            activity.NotifyAboutTask(NotificationType.TaskAssigned, task, [task.AssigneeId]);
        await db.SaveChangesAsync(ct);
        return await ReadAsync(id, ct);

        string? NameOf(Guid? userId) => userId is { } key ? people.GetValueOrDefault(key) : null;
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
            var task = await FindForAsync(TaskAction.Move, id, ct);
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

            var previous = task.Status;
            task.MoveTo(status, position.Value, clock.GetUtcNow());
            if (previous == status)
            {
                activity.Publish(RealtimeKind.Task, projectId, id); // Reordering is shown live but is not history.
            }
            else
            {
                Record("task.status_changed", task, new ChangeSet().Add("Status", previous, status));
                activity.NotifyAboutTask(
                    NotificationType.TaskStatusChanged, task, await StillMembersAsync([task.AssigneeId, task.CreatedById], ct),
                    status.ToString());
            }

            await db.SaveChangesAsync(ct);
        }, ct);
        return await ReadAsync(id, ct);
    }

    public async Task SetArchivedAsync(Guid id, bool archived, CancellationToken ct)
    {
        var task = await db.Tasks.SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw NotFound();
        await RequireAsync(TaskAction.Archive, task, ct);

        if (archived)
            task.Archive(clock.GetUtcNow());
        else
            task.Restore();
        Record(archived ? "task.archived" : "task.restored", task);
        await db.SaveChangesAsync(ct);
    }

    public async Task<CommentDto> AddCommentAsync(Guid id, AddCommentRequest request, CancellationToken ct)
    {
        var task = await FindForAsync(TaskAction.Comment, id, ct);
        var comment = new TaskComment(task.WorkspaceId, id, currentUser.Id, request.Body, clock.GetUtcNow());
        db.TaskComments.Add(comment);
        Record("task.commented", task);
        var involved = await db.TaskComments.Where(c => c.TaskId == id).Select(c => (Guid?)c.AuthorId).Distinct().ToListAsync(ct);
        activity.NotifyAboutTask(NotificationType.TaskCommented, task,
            await StillMembersAsync([task.AssigneeId, task.CreatedById, .. involved], ct));
        await db.SaveChangesAsync(ct);
        var author = await db.Users.Where(u => u.Id == currentUser.Id).Select(u => u.FullName).SingleAsync(ct);
        return new CommentDto(comment.Id, new PersonDto(currentUser.Id, author), comment.Body, comment.CreatedAt);
    }

    private void Record(string action, TaskItem task, ChangeSet? changes = null)
    {
        activity.Record(action, AuditSubject.Task, task.Id, task.Title, changes, task.ProjectId);
        activity.Publish(RealtimeKind.Task, task.ProjectId, task.Id);
    }

    /// <summary>The creator or a commenter may have left the workspace since.</summary>
    private Task<List<Guid?>> StillMembersAsync(IReadOnlyCollection<Guid?> userIds, CancellationToken ct) =>
        db.WorkspaceMembers.Where(m => userIds.Contains(m.UserId)).Select(m => (Guid?)m.UserId).ToListAsync(ct);

    private IQueryable<TaskItem> Column(Guid projectId, TaskItemStatus status) =>
        db.Tasks.Where(t => t.ProjectId == projectId && t.Status == status && t.ArchivedAt == null);

    private async Task<Access> LoadAccessAsync(Guid projectId, CancellationToken ct) =>
        await db.Projects.Where(p => p.Id == projectId)
            .Select(p => new Access(p.OwnerId == currentUser.Id, p.Team.Any(m => m.UserId == currentUser.Id)))
            .SingleOrDefaultAsync(ct) ?? throw ProjectService.NotFound();

    /// <summary>The one place that maps what someone wants to do with a task to the policy.</summary>
    private bool IsAllowed(TaskAction action, TaskItem task, Access access)
    {
        var role = tenant.RequireRole();
        return action switch
        {
            TaskAction.Comment => ProjectPolicy.CanContribute(role, access.IsOnTeam),
            TaskAction.Move => ProjectPolicy.CanMoveTask(
                role, access.IsLead, access.IsOnTeam, task.AssigneeId == currentUser.Id),
            _ => ProjectPolicy.CanManageTasks(role, access.IsLead)
        };
    }

    private async Task RequireAsync(TaskAction action, TaskItem task, CancellationToken ct)
    {
        if (!IsAllowed(action, task, await LoadAccessAsync(task.ProjectId, ct)))
            throw action == TaskAction.Move
                ? new ForbiddenException("forbidden", "You can only move tasks that are assigned to you.")
                : Forbidden();
    }

    private async Task<TaskItem> FindForAsync(TaskAction action, Guid id, CancellationToken ct)
    {
        var task = await db.Tasks.SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw NotFound();
        await RequireAsync(action, task, ct);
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
