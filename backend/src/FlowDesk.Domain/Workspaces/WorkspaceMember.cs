using FlowDesk.Domain.Common;
using FlowDesk.Domain.Users;

namespace FlowDesk.Domain.Workspaces;

public sealed class WorkspaceMember : ITenantOwned
{
    private WorkspaceMember() { }

    public WorkspaceMember(Guid workspaceId, Guid userId, WorkspaceRole role, DateTimeOffset joinedAt)
    {
        WorkspaceId = workspaceId;
        UserId = userId;
        Role = role;
        JoinedAt = joinedAt;
    }

    public Guid WorkspaceId { get; private set; }
    public Workspace Workspace { get; private set; } = null!;
    public Guid UserId { get; private set; }
    public User User { get; private set; } = null!;
    public WorkspaceRole Role { get; private set; }
    public DateTimeOffset JoinedAt { get; private set; }
}
