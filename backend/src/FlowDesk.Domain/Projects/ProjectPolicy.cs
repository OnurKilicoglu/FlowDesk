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

    /// <summary>
    /// Change anything about a task: its content, dates, labels, assignee, status and archive state.
    /// Creating a task or being assigned to it gives no such right.
    /// </summary>
    public static bool CanManageTasks(WorkspaceRole role, bool isLead) => CanManage(role, isLead);

    /// <summary>Add unassigned tasks to the first column and comment. The lead is always on the team.</summary>
    public static bool CanContribute(WorkspaceRole role, bool isOnTeam) => CanAdminister(role) || isOnTeam;

    /// <summary>Change a task's status and place on the board. Team members do so for their own tasks only.</summary>
    public static bool CanMoveTask(WorkspaceRole role, bool isLead, bool isOnTeam, bool isAssignee) =>
        CanManageTasks(role, isLead) || (isOnTeam && isAssignee);
}
