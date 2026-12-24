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

    public void ChangeRole(WorkspaceRole role)
    {
        if (Role == WorkspaceRole.Owner || role == WorkspaceRole.Owner)
            throw new DomainException("The owner role can only change hands by transferring ownership.");
        Role = role;
    }

    /// <summary>First half of a transfer; must be saved in the same transaction as <see cref="TakeOwnership"/>.</summary>
    public void StepDownAsOwner()
    {
        if (Role != WorkspaceRole.Owner)
            throw new DomainException("Only the owner can hand over ownership.");
        Role = WorkspaceRole.Admin;
    }

    public void TakeOwnership() => Role = WorkspaceRole.Owner;
}
