using FlowDesk.Domain.Common;
using FlowDesk.Domain.Users;

namespace FlowDesk.Domain.Workspaces;

public enum InvitationStatus
{
    Pending,
    Accepted,
    Revoked,
    Expired
}

/// <summary>A single-use offer to join a workspace, bound to one email address.</summary>
public sealed class WorkspaceInvitation : Entity, ITenantOwned
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    private WorkspaceInvitation() { }

    public WorkspaceInvitation(
        Guid workspaceId, string email, WorkspaceRole role, string tokenHash, Guid invitedById, DateTimeOffset now)
    {
        if (role == WorkspaceRole.Owner)
            throw new DomainException("Nobody can be invited as owner.");

        WorkspaceId = workspaceId;
        Email = Guard.Required(User.NormalizeEmail(email), User.EmailMaxLength, "Email");
        Role = role;
        TokenHash = tokenHash;
        InvitedById = invitedById;
        CreatedAt = now;
        ExpiresAt = now + Lifetime;
    }

    public Guid WorkspaceId { get; private set; }
    public Workspace Workspace { get; private set; } = null!;
    public string Email { get; private set; } = null!;
    public WorkspaceRole Role { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public Guid InvitedById { get; private set; }
    public User InvitedBy { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? AcceptedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public InvitationStatus StatusAt(DateTimeOffset now) => this switch
    {
        { AcceptedAt: not null } => InvitationStatus.Accepted,
        { RevokedAt: not null } => InvitationStatus.Revoked,
        _ when now >= ExpiresAt => InvitationStatus.Expired,
        _ => InvitationStatus.Pending
    };

    public WorkspaceMember Accept(Guid userId, DateTimeOffset now)
    {
        if (StatusAt(now) != InvitationStatus.Pending)
            throw new DomainException("This invitation can no longer be accepted.");
        AcceptedAt = now;
        return new WorkspaceMember(WorkspaceId, userId, Role, now);
    }

    public void Revoke(DateTimeOffset now)
    {
        if (AcceptedAt is not null)
            throw new DomainException("An accepted invitation cannot be revoked.");
        RevokedAt ??= now;
    }
}
