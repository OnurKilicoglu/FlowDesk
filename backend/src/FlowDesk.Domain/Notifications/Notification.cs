using FlowDesk.Domain.Common;
using FlowDesk.Domain.Tasks;
using FlowDesk.Domain.Workspaces;

namespace FlowDesk.Domain.Notifications;

public enum NotificationType
{
    TaskAssigned,
    TaskStatusChanged,
    TaskCommented,
    TaskDueSoon
}

public sealed class Notification : Entity, ITenantOwned
{
    public const int MessageMaxLength = 300;

    private Notification() { }

    public Notification(
        Guid workspaceId, Guid recipientId, NotificationType type, string message, Guid? taskId, DateTimeOffset now)
    {
        WorkspaceId = workspaceId;
        RecipientId = recipientId;
        Type = type;
        Message = Guard.Required(message, MessageMaxLength, "Message");
        TaskId = taskId;
        CreatedAt = now;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid RecipientId { get; private set; }
    public WorkspaceMember Recipient { get; private set; } = null!;
    public NotificationType Type { get; private set; }
    public string Message { get; private set; } = null!;
    public Guid? TaskId { get; private set; }
    public TaskItem? Task { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ReadAt { get; private set; }
}
