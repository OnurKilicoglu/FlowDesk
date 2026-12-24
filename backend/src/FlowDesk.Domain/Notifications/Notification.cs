using FlowDesk.Domain.Common;
using FlowDesk.Domain.Tasks;
using FlowDesk.Domain.Users;
using FlowDesk.Domain.Workspaces;

namespace FlowDesk.Domain.Notifications;

public enum NotificationType
{
    TaskAssigned,
    TaskStatusChanged,
    TaskCommented,
    TaskDueSoon,
    WorkspaceInvited
}

/// <summary>
/// Stores facts rather than a sentence, so each reader sees it in their own language. While a
/// notification is unread, further events of the same kind on the same task are folded into it.
/// </summary>
public sealed class Notification : Entity, ITenantOwned
{
    public const int SubjectMaxLength = 200;
    public const int DetailMaxLength = 40;
    public const int DedupKeyMaxLength = 80;

    private Notification() { }

    public Notification(
        Guid workspaceId, Guid recipientId, Guid? actorId, NotificationType type, string subject, string? detail,
        Guid? projectId, Guid? taskId, string? dedupKey, DateTimeOffset now)
    {
        WorkspaceId = workspaceId;
        RecipientId = recipientId;
        ActorId = actorId;
        Type = type;
        Subject = Guard.Required(subject, SubjectMaxLength, "Subject");
        Detail = Guard.Optional(detail, DetailMaxLength, "Detail");
        ProjectId = projectId;
        TaskId = taskId;
        DedupKey = dedupKey;
        CreatedAt = now;
    }

    public Guid WorkspaceId { get; private set; }
    public Workspace Workspace { get; private set; } = null!;
    public Guid RecipientId { get; private set; }
    public User Recipient { get; private set; } = null!;
    public Guid? ActorId { get; private set; }
    public User? Actor { get; private set; }
    public NotificationType Type { get; private set; }
    /// <summary>Title of the task or name of the workspace at that time.</summary>
    public string Subject { get; private set; } = null!;
    /// <summary>The new status, or the due date.</summary>
    public string? Detail { get; private set; }
    public Guid? ProjectId { get; private set; }
    public Guid? TaskId { get; private set; }
    public TaskItem? Task { get; private set; }
    public int Occurrences { get; private set; } = 1;
    /// <summary>Set for events that may be announced only once, even after being read.</summary>
    public string? DedupKey { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ReadAt { get; private set; }
}
