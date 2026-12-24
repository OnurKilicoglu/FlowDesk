using FlowDesk.Domain.Users;
using FlowDesk.Domain.Workspaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FlowDesk.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.Property(u => u.Email).HasMaxLength(User.EmailMaxLength);
        builder.Property(u => u.FullName).HasMaxLength(User.FullNameMaxLength);
        builder.Property(u => u.PasswordHash).HasMaxLength(256);
        builder.HasIndex(u => u.Email).IsUnique();
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.Property(t => t.TokenHash).HasMaxLength(64);
        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasIndex(t => t.FamilyId);
        builder.HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);

        // Maps to PostgreSQL's xmin: only one of two concurrent rotations can win.
        builder.Property<uint>("Version").IsRowVersion();
    }
}

internal sealed class WorkspaceConfiguration : IEntityTypeConfiguration<Workspace>
{
    public void Configure(EntityTypeBuilder<Workspace> builder)
    {
        builder.Property(w => w.Name).HasMaxLength(Workspace.NameMaxLength);
        builder.Property(w => w.Slug).HasMaxLength(Workspace.SlugMaxLength);
        builder.HasIndex(w => w.Slug).IsUnique();
    }
}

internal sealed class WorkspaceMemberConfiguration : IEntityTypeConfiguration<WorkspaceMember>
{
    public void Configure(EntityTypeBuilder<WorkspaceMember> builder)
    {
        builder.HasKey(m => new { m.WorkspaceId, m.UserId });
        builder.HasOne(m => m.Workspace).WithMany(w => w.Members)
            .HasForeignKey(m => m.WorkspaceId).OnDelete(DeleteBehavior.Cascade);
        // At most one owner. Together with the rule that an owner can only hand over, never leave
        // or be demoted, every workspace always has exactly one.
        builder.HasIndex(m => m.WorkspaceId).IsUnique().HasFilter("role = 'Owner'")
            .HasDatabaseName("ix_workspace_members_single_owner");
        // Stops a stale request from removing someone who has just become the owner.
        builder.Property<uint>("Version").IsRowVersion();
        builder.HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class WorkspaceInvitationConfiguration : IEntityTypeConfiguration<WorkspaceInvitation>
{
    public void Configure(EntityTypeBuilder<WorkspaceInvitation> builder)
    {
        builder.Property(i => i.Email).HasMaxLength(User.EmailMaxLength);
        builder.Property(i => i.TokenHash).HasMaxLength(64);
        builder.HasIndex(i => i.TokenHash).IsUnique();
        builder.HasIndex(i => new { i.WorkspaceId, i.Email }).IsUnique()
            .HasFilter("accepted_at IS NULL AND revoked_at IS NULL")
            .HasDatabaseName("ix_workspace_invitations_single_open");
        builder.HasIndex(i => new { i.WorkspaceId, i.CreatedAt });
        // Two people opening the same link at once: only one update can win.
        builder.Property<uint>("Version").IsRowVersion();
        builder.HasOne(i => i.Workspace).WithMany()
            .HasForeignKey(i => i.WorkspaceId).OnDelete(DeleteBehavior.Cascade);
        // References the user, not the membership, so history survives when the inviter leaves.
        builder.HasOne(i => i.InvitedBy).WithMany()
            .HasForeignKey(i => i.InvitedById).OnDelete(DeleteBehavior.Restrict);
    }
}
