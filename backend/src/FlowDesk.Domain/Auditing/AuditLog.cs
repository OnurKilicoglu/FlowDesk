using FlowDesk.Domain.Common;
using FlowDesk.Domain.Users;

namespace FlowDesk.Domain.Auditing;

public enum AuditSubject
{
    Workspace,
    Member,
    Invitation,
    Customer,
    Project,
    Task
}

/// <summary>
/// Append-only record. <see cref="EntityId"/> is deliberately not a foreign key:
/// the entry has to outlive the record it describes.
/// </summary>
public sealed class AuditLog : Entity, ITenantOwned
{
    public const int ActionMaxLength = 80;
    public const int NameMaxLength = 200;

    private AuditLog() { }

    public AuditLog(
        Guid workspaceId, Guid actorId, string action, AuditSubject entityType, Guid entityId,
        string? name, Guid? projectId, string changes, DateTimeOffset now)
    {
        WorkspaceId = workspaceId;
        ActorId = actorId;
        Action = Guard.Required(action, ActionMaxLength, "Action");
        EntityType = entityType;
        EntityId = entityId;
        Name = Guard.Optional(name, NameMaxLength, "Name");
        ProjectId = projectId;
        Changes = changes;
        OccurredAt = now;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid ActorId { get; private set; }
    public User Actor { get; private set; } = null!;
    public string Action { get; private set; } = null!;
    public AuditSubject EntityType { get; private set; }
    public Guid EntityId { get; private set; }
    /// <summary>What the record was called at that time.</summary>
    public string? Name { get; private set; }
    public Guid? ProjectId { get; private set; }
    /// <summary>JSON array of changed fields. Personal data appears by field name only, without values.</summary>
    public string Changes { get; private set; } = "[]";
    public DateTimeOffset OccurredAt { get; private set; }
}
