using FlowDesk.Application.Common;
using FlowDesk.Domain.Auditing;
using FlowDesk.Domain.Common;
using FlowDesk.Domain.Customers;
using FlowDesk.Domain.Notifications;
using FlowDesk.Domain.Projects;
using FlowDesk.Domain.Tasks;
using FlowDesk.Domain.Users;
using FlowDesk.Domain.Workspaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FlowDesk.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenant)
    : DbContext(options), IAppDbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<WorkspaceMember> WorkspaceMembers => Set<WorkspaceMember>();
    public DbSet<WorkspaceInvitation> WorkspaceInvitations => Set<WorkspaceInvitation>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectMember> ProjectMembers => Set<ProjectMember>();
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<TaskComment> TaskComments => Set<TaskComment>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // EF re-evaluates context members per query, so the cached model stays tenant-neutral.
    private Guid? CurrentWorkspaceId => tenant.WorkspaceId;

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        // Enums are stored by name: readable in SQL and safe against reordering.
        configuration.Properties<WorkspaceRole>().HaveConversion<string>().HaveMaxLength(32);
        configuration.Properties<CustomerStatus>().HaveConversion<string>().HaveMaxLength(32);
        configuration.Properties<ProjectStatus>().HaveConversion<string>().HaveMaxLength(32);
        configuration.Properties<TaskItemStatus>().HaveConversion<string>().HaveMaxLength(32);
        configuration.Properties<Priority>().HaveConversion<string>().HaveMaxLength(32);
        configuration.Properties<NotificationType>().HaveConversion<string>().HaveMaxLength(32);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        modelBuilder.HasDbFunction(typeof(TextSearch).GetMethod(nameof(TextSearch.Fold))!).HasName("search_fold");

        // Applied by interface, so a new tenant entity cannot be added without its filter.
        var apply = typeof(AppDbContext).GetMethod(
            nameof(ApplyTenantFilter),
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        foreach (var type in modelBuilder.Model.GetEntityTypes().Select(t => t.ClrType).ToList())
        {
            if (typeof(ITenantOwned).IsAssignableFrom(type))
                apply.MakeGenericMethod(type).Invoke(this, [modelBuilder]);
        }
    }

    private void ApplyTenantFilter<T>(ModelBuilder modelBuilder) where T : class, ITenantOwned =>
        modelBuilder.Entity<T>().HasQueryFilter(QueryFilters.Tenant, e => e.WorkspaceId == CurrentWorkspaceId);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        GuardTenantWrites();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        GuardTenantWrites();
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           { SqlState: PostgresErrorCodes.ForeignKeyViolation }
                                           && ex.Entries.Any(e => e.State == EntityState.Deleted))
        {
            throw new ConflictException("in_use", "This record is still in use and cannot be removed.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Pre-checks give nicer messages; the index is what actually closes the race.
            throw new ConflictException("duplicate", "A record with the same unique value already exists.");
        }
    }

    public async Task InTransactionAsync(Func<Task> work, CancellationToken cancellationToken)
    {
        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        await work();
        await transaction.CommitAsync(cancellationToken);
    }

    public Task LockProjectAsync(Guid projectId, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync(
            $"SELECT 1 FROM projects WHERE id = {projectId} AND workspace_id = {CurrentWorkspaceId} FOR UPDATE",
            cancellationToken);

    /// <summary>Query filters only protect reads; this stops writes that leave the current tenant.</summary>
    private void GuardTenantWrites()
    {
        foreach (var entry in ChangeTracker.Entries<ITenantOwned>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;

            var property = entry.Property(e => e.WorkspaceId);
            var original = entry.State == EntityState.Added ? property.CurrentValue : property.OriginalValue;
            if (tenant.WorkspaceId is null
                || property.CurrentValue != tenant.WorkspaceId
                || original != tenant.WorkspaceId)
            {
                throw new InvalidOperationException(
                    $"Blocked a cross-tenant write to {entry.Metadata.ClrType.Name}.");
            }
        }
    }
}
