using FlowDesk.Domain.Common;
using FlowDesk.Domain.Projects;
using FlowDesk.Domain.Users;
using FlowDesk.Domain.Workspaces;

namespace FlowDesk.Domain.Tasks;

public enum TaskItemStatus
{
    ToDo,
    InProgress,
    Review,
    Done
}

/// <summary>Named TaskItem to avoid clashing with System.Threading.Tasks.Task.</summary>
public sealed class TaskItem : Entity, ITenantOwned
{
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 8000;

    private TaskItem() { }

    public TaskItem(
        Guid workspaceId, Guid projectId, string title, Guid createdById,
        Guid? assigneeId, Priority priority, DateOnly? dueDate, DateTimeOffset now)
    {
        WorkspaceId = workspaceId;
        ProjectId = projectId;
        Title = Guard.Required(title, TitleMaxLength, "Title");
        CreatedById = createdById;
        AssigneeId = assigneeId;
        Priority = priority;
        DueDate = dueDate;
        Status = TaskItemStatus.ToDo;
        CreatedAt = UpdatedAt = now;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid ProjectId { get; private set; }
    public Project Project { get; private set; } = null!;
    public string Title { get; private set; } = null!;
    public string? Description { get; private set; }
    public TaskItemStatus Status { get; private set; }
    public Priority Priority { get; private set; }
    /// <summary>Sort key inside a Kanban column.</summary>
    public decimal Position { get; private set; }
    public Guid? AssigneeId { get; private set; }
    public WorkspaceMember? Assignee { get; private set; }
    public Guid CreatedById { get; private set; }
    public User CreatedBy { get; private set; } = null!;
    public DateOnly? DueDate { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void MoveTo(TaskItemStatus status, decimal position, DateTimeOffset now)
    {
        // Reordering inside Done must not reset the original completion time.
        CompletedAt = status == TaskItemStatus.Done ? CompletedAt ?? now : null;
        Status = status;
        Position = position;
        UpdatedAt = now;
    }
}

public sealed class TaskComment : Entity, ITenantOwned
{
    public const int BodyMaxLength = 4000;

    private TaskComment() { }

    public TaskComment(Guid workspaceId, Guid taskId, Guid authorId, string body, DateTimeOffset now)
    {
        WorkspaceId = workspaceId;
        TaskId = taskId;
        AuthorId = authorId;
        Body = Guard.Required(body, BodyMaxLength, "Comment");
        CreatedAt = now;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid TaskId { get; private set; }
    public TaskItem Task { get; private set; } = null!;
    public Guid AuthorId { get; private set; }
    public User Author { get; private set; } = null!;
    public string Body { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
}
