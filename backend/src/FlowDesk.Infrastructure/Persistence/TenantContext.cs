using FlowDesk.Application.Common;

namespace FlowDesk.Infrastructure.Persistence;

public sealed class TenantContext : ITenantContext
{
    public Guid? WorkspaceId { get; private set; }

    /// <summary>Call only after the user's membership in the workspace has been verified.</summary>
    public void Set(Guid workspaceId)
    {
        if (WorkspaceId is not null && WorkspaceId != workspaceId)
            throw new InvalidOperationException("The tenant cannot change within a request.");
        WorkspaceId = workspaceId;
    }
}
