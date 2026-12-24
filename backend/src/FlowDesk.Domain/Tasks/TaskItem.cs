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

public sealed record TaskDetails(
    string Title, string? Description, Guid? AssigneeId, Priority Priority,
    DateOnly? StartDate, DateOnly? DueDate, IReadOnlyCollection<string> Labels);

/// <summary>Named TaskItem to avoid clashing with System.Threading.Tasks.Task.</summary>
public sealed class TaskItem : Entity, ITenantOwned
{
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 8000;
    public const int LabelMaxLength = 30;
    public const int MaxLabels = 8;

    private TaskItem() { }

    public TaskItem(
        Guid workspaceId, Guid projectId, string title, Guid createdById,
        Guid? assigneeId, Priority priority, DateOnly? dueDate, DateTimeOffset now)
    {
        WorkspaceId = workspaceId;
        ProjectId = projectId;
        CreatedById = createdById;
        Status = TaskItemStatus.ToDo;
        CreatedAt = now;
        Update(new TaskDetails(title, null, assigneeId, priority, null, dueDate, []), now);
    }

    public void Update(TaskDetails details, DateTimeOffset now)
    {
        if (details.StartDate > details.DueDate)
            throw new DomainException("Due date cannot be earlier than start date.");

        var labels = details.Labels
            .Select(l => Guard.Required(l, LabelMaxLength, "Label"))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (labels.Length > MaxLabels)
            throw new DomainException($"A task can have at most {MaxLabels} labels.");

        Title = Guard.Required(details.Title, TitleMaxLength, "Title");
        Description = Guard.Optional(details.Description, DescriptionMaxLength, "Description");
        AssigneeId = details.AssigneeId;
        Priority = details.Priority;
        StartDate = details.StartDate;
        DueDate = details.DueDate;
        if (!Labels.SequenceEqual(labels))
            Labels = labels;
        UpdatedAt = now;
    }

    public void Unassign(DateTimeOffset now)
    {
        AssigneeId = null;
        UpdatedAt = now;
    }

    public void Archive(DateTimeOffset now) => ArchivedAt ??= now;

    public void Restore() => ArchivedAt = null;

    /// <summary>Gives the task a fresh sort key without treating it as a change made by a user.</summary>
    public void Reposition(decimal position) => Position = position;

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
    public DateOnly? StartDate { get; private set; }
    public DateOnly? DueDate { get; private set; }
    public string[] Labels { get; private set; } = [];
    public DateTimeOffset? CompletedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? ArchivedAt { get; private set; }

    /// <summary>Changes with every update; clients send it back so stale edits are detected.</summary>
    public uint Version { get; private set; }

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
