using FlowDesk.Domain.Workspaces;

namespace FlowDesk.Domain.Projects;

/// <summary>
/// What someone may do in a project. Every workspace member can read; writing depends on the
/// workspace role or on the person's part in this particular project.
/// </summary>
public static class ProjectPolicy
{
    /// <summary>Create and delete projects, choose their lead, and maintain customers.</summary>
    public static bool CanAdminister(WorkspaceRole role) => role >= WorkspaceRole.Admin;

    /// <summary>Edit the project and its team.</summary>
    public static bool CanManage(WorkspaceRole role, bool isLead) => CanAdminister(role) || isLead;

    /// <summary>Decide who works on a task: assign, reassign and unassign, for others or oneself.</summary>
    public static bool CanAssignTasks(WorkspaceRole role, bool isLead) => CanManage(role, isLead);

    /// <summary>Create, edit, move and comment on tasks, except for who they are assigned to. The lead is always on the team.</summary>
    public static bool CanContribute(WorkspaceRole role, bool isOnTeam) => CanAdminister(role) || isOnTeam;

    public static bool CanArchiveTask(WorkspaceRole role, bool isLead, bool isOnTeam, bool isCreator) =>
        CanManage(role, isLead) || (isOnTeam && isCreator);
}
