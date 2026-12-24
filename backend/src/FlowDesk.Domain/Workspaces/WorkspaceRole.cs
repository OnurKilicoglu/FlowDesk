namespace FlowDesk.Domain.Workspaces;

/// <summary>Ordered from least to most privileged; comparisons rely on it.</summary>
public enum WorkspaceRole
{
    Member,
    Admin,
    Owner
}
