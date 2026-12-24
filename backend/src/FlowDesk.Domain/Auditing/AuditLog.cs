using FlowDesk.Domain.Common;
using FlowDesk.Domain.Users;

namespace FlowDesk.Domain.Auditing;

/// <summary>
/// Append-only record. <see cref="EntityId"/> is deliberately not a foreign key:
/// the entry has to outlive the record it describes.
/// </summary>
public sealed class AuditLog : Entity, ITenantOwned
{
    public const int ActionMaxLength = 80;
    public const int EntityTypeMaxLength = 80;

    private AuditLog() { }

    public AuditLog(Guid workspaceId, Guid actorId, string action, string entityType, Guid entityId, DateTimeOffset now)
    {
        WorkspaceId = workspaceId;
        ActorId = actorId;
        Action = Guard.Required(action, ActionMaxLength, "Action");
        EntityType = Guard.Required(entityType, EntityTypeMaxLength, "Entity type");
        EntityId = entityId;
        OccurredAt = now;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid ActorId { get; private set; }
    public User Actor { get; private set; } = null!;
    public string Action { get; private set; } = null!;
    public string EntityType { get; private set; } = null!;
    public Guid EntityId { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
}
