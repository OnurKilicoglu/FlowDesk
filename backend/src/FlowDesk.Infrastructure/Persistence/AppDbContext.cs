using FlowDesk.Application.Common;
using FlowDesk.Application.Dashboard;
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

public sealed class AppDbContext(
    DbContextOptions<AppDbContext> options, ITenantContext tenant, PostCommitActions? postCommit = null)
    : DbContext(options), IAppDbContext
{
    private readonly List<Notification> _notifications = [];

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
        configuration.Properties<AuditSubject>().HaveConversion<string>().HaveMaxLength(32);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        modelBuilder.HasDbFunction(typeof(TextSearch).GetMethod(nameof(TextSearch.Fold))!).HasName("search_fold");
        modelBuilder.HasDbFunction(typeof(LocalTime).GetMethod(nameof(LocalTime.DayOf))!).HasName("local_day");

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
        if (Database.CurrentTransaction is not null)
            return await SaveAsync(acceptAllChangesOnSuccess, cancellationToken);

        // Notifications are written by a statement of their own, so the two need a transaction.
        var saved = 0;
        if (_notifications.Count > 0)
            await InTransactionAsync(async () => saved = await SaveAsync(acceptAllChangesOnSuccess, cancellationToken), cancellationToken);
        else
        {
            saved = await SaveAsync(acceptAllChangesOnSuccess, cancellationToken);
            await FlushPostCommitAsync();
        }

        return saved;
    }

    private async Task<int> SaveAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken)
    {
        try
        {
            var saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            await SaveNotificationsAsync(cancellationToken);
            return saved;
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
        try
        {
            await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
            await work();
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            // Nothing was stored, so nothing may be announced.
            _notifications.Clear();
            postCommit?.Discard();
            throw;
        }

        await FlushPostCommitAsync();
    }

    private Task FlushPostCommitAsync() => postCommit?.FlushAsync() ?? Task.CompletedTask;

    public void AddNotification(Notification notification) => _notifications.Add(notification);

    private async Task SaveNotificationsAsync(CancellationToken cancellationToken)
    {
        // In a fixed order, so two transactions cannot wait for each other's rows.
        foreach (var n in _notifications.OrderBy(n => n.RecipientId))
        {
            if (n.WorkspaceId != tenant.WorkspaceId)
                throw new InvalidOperationException("Blocked a cross-tenant notification.");
            var type = n.Type.ToString();
            if (n.DedupKey is null)
            {
                await Database.ExecuteSqlAsync(
                    $"""
                     INSERT INTO notifications (id, workspace_id, recipient_id, actor_id, type, subject, detail,
                                                project_id, task_id, occurrences, created_at)
                     VALUES ({n.Id}, {n.WorkspaceId}, {n.RecipientId}, {n.ActorId}, {type}, {n.Subject}, {n.Detail},
                             {n.ProjectId}, {n.TaskId}, 1, {n.CreatedAt})
                     ON CONFLICT (recipient_id, type, task_id) WHERE read_at IS NULL AND dedup_key IS NULL
                     DO UPDATE SET occurrences = notifications.occurrences + 1, created_at = excluded.created_at,
                                   actor_id = excluded.actor_id, subject = excluded.subject, detail = excluded.detail
                     """, cancellationToken);
            }
            else
            {
                await Database.ExecuteSqlAsync(
                    $"""
                     INSERT INTO notifications (id, workspace_id, recipient_id, actor_id, type, subject, detail,
                                                project_id, task_id, occurrences, dedup_key, created_at)
                     VALUES ({n.Id}, {n.WorkspaceId}, {n.RecipientId}, {n.ActorId}, {type}, {n.Subject}, {n.Detail},
                             {n.ProjectId}, {n.TaskId}, 1, {n.DedupKey}, {n.CreatedAt})
                     ON CONFLICT (recipient_id, dedup_key) WHERE dedup_key IS NOT NULL DO NOTHING
                     """, cancellationToken);
            }
        }

        _notifications.Clear();
    }

    public async Task<Period?> GetPeriodAsync(
        string timeZone, int days, DateTimeOffset now, CancellationToken cancellationToken)
    {
        try
        {
            return await Database.SqlQuery<Period>(
                $"""
                 SELECT d.today,
                        (d.today - {days} + 1)::timestamp AT TIME ZONE {timeZone} AS "from",
                        (d.today - {2 * days} + 1)::timestamp AT TIME ZONE {timeZone} AS previous_from
                 FROM (SELECT local_day({now}, {timeZone}) AS today) d
                 """).SingleAsync(cancellationToken);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.InvalidParameterValue)
        {
            return null;
        }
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

            if (entry.Entity is AuditLog && entry.State != EntityState.Added)
                throw new InvalidOperationException("The audit log is append-only.");

            var property = entry.Property(e => e.WorkspaceId);
            var original = entry.State == EntityState.Added ? property.CurrentValue : property.OriginalValue;
            if (tenant.WorkspaceId is null
                || property.CurrentValue != tenant.WorkspaceId
                || original != tenant.WorkspaceId)
            {
                throw new InvalidOperationException(
                    $"Blocked a cross-tenant write to {entry.Metadata.ClrType.Name}.");
            }

            postCommit?.MarkChanged(property.CurrentValue);
        }
    }
}
