namespace FlowDesk.Domain.Workspaces;

/// <summary>
/// Who may do what to whom. An admin manages members but nobody at or above their own
/// level, so no one can grant or revoke a privilege they could not hold themselves.
/// </summary>
public static class WorkspacePolicy
{
    /// <summary>Also governs revoking an invitation for that role.</summary>
    public static bool CanInvite(WorkspaceRole actor, WorkspaceRole invitedAs) =>
        CanManage(actor, invitedAs);

    public static bool CanRemove(WorkspaceRole actor, WorkspaceRole target) =>
        CanManage(actor, target);

    public static bool CanChangeRole(WorkspaceRole actor, WorkspaceRole from, WorkspaceRole to) =>
        actor == WorkspaceRole.Owner && from != WorkspaceRole.Owner && to != WorkspaceRole.Owner;

    private static bool CanManage(WorkspaceRole actor, WorkspaceRole other) =>
        actor >= WorkspaceRole.Admin && actor > other;
}
