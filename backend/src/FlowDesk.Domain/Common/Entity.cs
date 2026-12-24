namespace FlowDesk.Domain.Common;

public abstract class Entity
{
    // Version 7 GUIDs are time-ordered, which keeps B-tree inserts sequential.
    public Guid Id { get; private init; } = Guid.CreateVersion7();
}
