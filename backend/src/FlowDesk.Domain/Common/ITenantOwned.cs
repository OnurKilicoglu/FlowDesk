namespace FlowDesk.Domain.Common;

/// <summary>
/// Marks data that belongs to exactly one workspace. The DbContext applies a tenant
/// query filter and a write guard to every type implementing this interface.
/// </summary>
public interface ITenantOwned
{
    Guid WorkspaceId { get; }
}
