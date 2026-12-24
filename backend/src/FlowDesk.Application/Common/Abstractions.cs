using FlowDesk.Application.Dashboard;
using FlowDesk.Domain.Auditing;
using FlowDesk.Domain.Customers;
using FlowDesk.Domain.Notifications;
using FlowDesk.Domain.Projects;
using FlowDesk.Domain.Tasks;
using FlowDesk.Domain.Users;
using FlowDesk.Domain.Workspaces;
using Microsoft.EntityFrameworkCore;

namespace FlowDesk.Application.Common;

/// <summary>
/// The persistence port. EF Core's DbSet already is a repository and DbContext a unit
/// of work, so no further repository layer is stacked on top.
/// </summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Workspace> Workspaces { get; }
    DbSet<WorkspaceMember> WorkspaceMembers { get; }
    DbSet<WorkspaceInvitation> WorkspaceInvitations { get; }
    DbSet<Customer> Customers { get; }
    DbSet<Project> Projects { get; }
    DbSet<ProjectMember> ProjectMembers { get; }
    DbSet<TaskItem> Tasks { get; }
    DbSet<TaskComment> TaskComments { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<AuditLog> AuditLogs { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Runs work that needs several saves as one unit: everything commits or nothing does.</summary>
    Task InTransactionAsync(Func<Task> work, CancellationToken cancellationToken);

    /// <summary>
    /// Holds the project row until the surrounding transaction ends, so changes to the order
    /// of its tasks happen one after another.
    /// </summary>
    Task LockProjectAsync(Guid projectId, CancellationToken cancellationToken);

    /// <summary>
    /// Stores a notification with the next save. It is merged into an unread one of the same kind
    /// for the same task, or skipped when its key has been used before.
    /// </summary>
    void AddNotification(Notification notification);

    /// <summary>Resolves a reporting period in a time zone; null when the zone is unknown.</summary>
    Task<Period?> GetPeriodAsync(string timeZone, int days, DateTimeOffset now, CancellationToken cancellationToken);
}

public static class QueryFilters
{
    /// <summary>
    /// Ignoring this filter crosses tenant boundaries. It is legitimate only where no tenant
    /// can be known: listing one's own workspaces or notifications, checking membership, and
    /// looking up an invitation by its secret token.
    /// </summary>
    public const string Tenant = "Tenant";
}

/// <summary>
/// The workspace the current request operates on. Null until server-side membership
/// checks have resolved it; tenant data is unreachable while it is null.
/// </summary>
public interface ITenantContext
{
    Guid? WorkspaceId { get; }

    /// <summary>The current user's role there, read from the database for this request.</summary>
    WorkspaceRole? Role { get; }
}

/// <summary>Opens the tenant for the rest of the request. Call only after access has been verified.</summary>
public interface ITenantScope : ITenantContext
{
    void Enter(Guid workspaceId, WorkspaceRole role);
}

public static class TenantContextExtensions
{
    public static Guid RequireWorkspaceId(this ITenantContext tenant) =>
        tenant.WorkspaceId ?? throw new InvalidOperationException("No workspace has been resolved for this request.");

    public static WorkspaceRole RequireRole(this ITenantContext tenant) =>
        tenant.Role ?? throw new InvalidOperationException("No workspace has been resolved for this request.");
}

public interface ICurrentUser
{
    Guid Id { get; }
}
