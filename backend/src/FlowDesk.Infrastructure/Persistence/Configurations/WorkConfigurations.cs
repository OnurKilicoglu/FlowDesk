using FlowDesk.Domain.Auditing;
using FlowDesk.Domain.Customers;
using FlowDesk.Domain.Notifications;
using FlowDesk.Domain.Projects;
using FlowDesk.Domain.Tasks;
using FlowDesk.Domain.Users;
using FlowDesk.Domain.Workspaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FlowDesk.Infrastructure.Persistence.Configurations;

// References between tenant-owned tables are composite (workspace_id, id) foreign keys.
// Even if application code were wrong, PostgreSQL rejects a row in workspace A that
// points at a row in workspace B.
//
// Owner, assignee and customer references are RESTRICT, so a member or customer that is
// still in use cannot vanish silently. Deleting a workspace therefore means deleting its
// projects first (which cascades to tasks), then the workspace.

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.Property(c => c.CompanyName).HasMaxLength(Customer.CompanyNameMaxLength);
        builder.Property(c => c.ContactName).HasMaxLength(Customer.ContactNameMaxLength);
        builder.Property(c => c.Industry).HasMaxLength(Customer.IndustryMaxLength);
        builder.Property(c => c.Address).HasMaxLength(Customer.AddressMaxLength);
        builder.Property(c => c.Notes).HasMaxLength(Customer.NotesMaxLength);
        builder.Property(c => c.Email).HasMaxLength(User.EmailMaxLength);
        builder.Property(c => c.Phone).HasMaxLength(Customer.PhoneMaxLength);
        builder.HasIndex(c => new { c.WorkspaceId, c.CompanyName }).IsUnique();
        builder.HasIndex(c => new { c.WorkspaceId, c.Status });
        builder.HasOne<Workspace>().WithMany().HasForeignKey(c => c.WorkspaceId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint("ck_projects_dates", "due_date >= start_date"));
        builder.Property(p => p.Name).HasMaxLength(Project.NameMaxLength);
        builder.Property(p => p.Description).HasMaxLength(Project.DescriptionMaxLength);
        builder.HasIndex(p => new { p.WorkspaceId, p.Name }).IsUnique();
        builder.HasIndex(p => new { p.WorkspaceId, p.Status });
        builder.HasIndex(p => new { p.WorkspaceId, p.DueDate });
        builder.HasOne<Workspace>().WithMany().HasForeignKey(p => p.WorkspaceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(p => p.Owner).WithMany()
            .HasForeignKey(p => new { p.WorkspaceId, p.OwnerId })
            .HasPrincipalKey(m => new { m.WorkspaceId, m.UserId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Customer).WithMany()
            .HasForeignKey(p => new { p.WorkspaceId, p.CustomerId })
            .HasPrincipalKey(c => new { c.WorkspaceId, c.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ProjectMemberConfiguration : IEntityTypeConfiguration<ProjectMember>
{
    public void Configure(EntityTypeBuilder<ProjectMember> builder)
    {
        builder.HasKey(m => new { m.ProjectId, m.UserId });
        builder.HasOne(m => m.Project).WithMany(p => p.Team)
            .HasForeignKey(m => new { m.WorkspaceId, m.ProjectId })
            .HasPrincipalKey(p => new { p.WorkspaceId, p.Id }).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(m => m.Member).WithMany()
            .HasForeignKey(m => new { m.WorkspaceId, m.UserId })
            .HasPrincipalKey(m => new { m.WorkspaceId, m.UserId }).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class TaskItemConfiguration : IEntityTypeConfiguration<TaskItem>
{
    public void Configure(EntityTypeBuilder<TaskItem> builder)
    {
        builder.ToTable("tasks", t => t.HasCheckConstraint("ck_tasks_dates", "due_date >= start_date"));
        builder.Property(t => t.Version).IsRowVersion();
        builder.Property(t => t.Title).HasMaxLength(TaskItem.TitleMaxLength);
        builder.Property(t => t.Description).HasMaxLength(TaskItem.DescriptionMaxLength);
        builder.HasIndex(t => new { t.WorkspaceId, t.ProjectId, t.Status, t.Position });
        builder.HasIndex(t => new { t.WorkspaceId, t.AssigneeId, t.Status });
        builder.HasIndex(t => new { t.WorkspaceId, t.DueDate }).HasFilter("completed_at IS NULL");
        builder.HasIndex(t => new { t.WorkspaceId, t.CompletedAt }).HasFilter("completed_at IS NOT NULL");
        builder.HasOne(t => t.Project).WithMany()
            .HasForeignKey(t => new { t.WorkspaceId, t.ProjectId })
            .HasPrincipalKey(p => new { p.WorkspaceId, p.Id }).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(t => t.Assignee).WithMany()
            .HasForeignKey(t => new { t.WorkspaceId, t.AssigneeId })
            .HasPrincipalKey(m => new { m.WorkspaceId, m.UserId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.CreatedBy).WithMany()
            .HasForeignKey(t => t.CreatedById).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TaskCommentConfiguration : IEntityTypeConfiguration<TaskComment>
{
    public void Configure(EntityTypeBuilder<TaskComment> builder)
    {
        builder.Property(c => c.Body).HasMaxLength(TaskComment.BodyMaxLength);
        builder.HasIndex(c => new { c.WorkspaceId, c.TaskId, c.CreatedAt });
        builder.HasOne(c => c.Task).WithMany()
            .HasForeignKey(c => new { c.WorkspaceId, c.TaskId })
            .HasPrincipalKey(t => new { t.WorkspaceId, t.Id }).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(c => c.Author).WithMany()
            .HasForeignKey(c => c.AuthorId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.Property(n => n.Subject).HasMaxLength(Notification.SubjectMaxLength);
        builder.Property(n => n.Detail).HasMaxLength(Notification.DetailMaxLength);
        builder.Property(n => n.DedupKey).HasMaxLength(Notification.DedupKeyMaxLength);
        builder.HasIndex(n => new { n.RecipientId, n.CreatedAt });
        // One unread notification per kind and task; repeats are merged into it.
        builder.HasIndex(n => new { n.RecipientId, n.Type, n.TaskId }).IsUnique()
            .HasFilter("read_at IS NULL AND dedup_key IS NULL").HasDatabaseName("ix_notifications_single_unread");
        builder.HasIndex(n => new { n.RecipientId, n.DedupKey }).IsUnique()
            .HasFilter("dedup_key IS NOT NULL").HasDatabaseName("ix_notifications_dedup_key");
        builder.HasOne(n => n.Workspace).WithMany()
            .HasForeignKey(n => n.WorkspaceId).OnDelete(DeleteBehavior.Cascade);
        // The user rather than the membership: someone invited is not a member yet.
        builder.HasOne(n => n.Recipient).WithMany()
            .HasForeignKey(n => n.RecipientId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(n => n.Actor).WithMany()
            .HasForeignKey(n => n.ActorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(n => n.Task).WithMany()
            .HasForeignKey(n => new { n.WorkspaceId, n.TaskId })
            .HasPrincipalKey(t => new { t.WorkspaceId, t.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        // A trigger in the migration rejects updates and deletes.
        builder.Property(a => a.Action).HasMaxLength(AuditLog.ActionMaxLength);
        builder.Property(a => a.Name).HasMaxLength(AuditLog.NameMaxLength);
        builder.Property(a => a.Changes).HasColumnType("jsonb");
        builder.HasIndex(a => new { a.WorkspaceId, a.OccurredAt });
        builder.HasIndex(a => new { a.WorkspaceId, a.EntityId, a.OccurredAt });
        builder.HasOne<Workspace>().WithMany().HasForeignKey(a => a.WorkspaceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(a => a.Actor).WithMany().HasForeignKey(a => a.ActorId).OnDelete(DeleteBehavior.Restrict);
    }
}
