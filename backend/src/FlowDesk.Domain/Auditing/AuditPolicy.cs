using FlowDesk.Domain.Workspaces;

namespace FlowDesk.Domain.Auditing;

public static class AuditPolicy
{
    /// <summary>
    /// Members see the history of what they can open anyway. Who was invited, removed or given
    /// another role is for admins and the owner.
    /// </summary>
    public static IReadOnlyList<AuditSubject> VisibleTo(WorkspaceRole role) =>
        role >= WorkspaceRole.Admin
            ? Enum.GetValues<AuditSubject>()
            : [AuditSubject.Customer, AuditSubject.Project, AuditSubject.Task];
}
