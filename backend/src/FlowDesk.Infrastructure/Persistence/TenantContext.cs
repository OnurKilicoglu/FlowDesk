using FlowDesk.Application.Common;
using FlowDesk.Domain.Workspaces;

namespace FlowDesk.Infrastructure.Persistence;

public sealed class TenantContext : ITenantScope
{
    public Guid? WorkspaceId { get; private set; }

    public WorkspaceRole? Role { get; private set; }

    public void Enter(Guid workspaceId, WorkspaceRole role)
    {
        if (WorkspaceId is not null && WorkspaceId != workspaceId)
            throw new InvalidOperationException("The tenant cannot change within a request.");
        WorkspaceId = workspaceId;
        Role = role;
    }
}
