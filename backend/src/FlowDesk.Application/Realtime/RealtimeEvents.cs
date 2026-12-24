namespace FlowDesk.Application.Realtime;

public enum RealtimeKind
{
    Task,
    Project,
    Customer,
    Member,
    Notification,
    AccessRevoked
}

/// <summary>
/// Says that something changed, never what it contains. Clients read the new state through the
/// API, so every permission check applies and nothing confidential travels over the socket.
/// With a user the event goes to that person only, otherwise to the whole workspace.
/// </summary>
public sealed record RealtimeEvent(
    RealtimeKind Kind, Guid? WorkspaceId = null, Guid? UserId = null, Guid? ProjectId = null, Guid? TaskId = null);

/// <summary>Collects events during a unit of work. They are sent after the database has committed.</summary>
public interface IRealtimeQueue
{
    void Add(RealtimeEvent realtimeEvent);

    /// <summary>For changes made without SaveChanges, such as bulk updates.</summary>
    Task FlushAsync();
}

public interface IRealtimePublisher
{
    Task PublishAsync(IReadOnlyCollection<RealtimeEvent> events);
}
