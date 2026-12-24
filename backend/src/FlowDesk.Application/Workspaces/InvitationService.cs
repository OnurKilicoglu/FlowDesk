using FlowDesk.Application.Activity;
using FlowDesk.Application.Auth;
using FlowDesk.Application.Common;
using FlowDesk.Application.Realtime;
using FlowDesk.Domain.Auditing;
using FlowDesk.Domain.Notifications;
using FlowDesk.Domain.Users;
using FlowDesk.Domain.Workspaces;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FlowDesk.Application.Workspaces;

public sealed record InviteRequest(string Email, WorkspaceRole? Role);

public sealed record InvitationTokenRequest(string Token);

public sealed record InvitationDto(
    Guid Id, string Email, WorkspaceRole Role, InvitationStatus Status, string InvitedBy,
    DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);

/// <summary>The token appears here once and cannot be read again; only its hash is stored.</summary>
public sealed record CreatedInvitationDto(InvitationDto Invitation, string Token);

public sealed record InvitationPreviewDto(string WorkspaceName, string Email, WorkspaceRole Role, string InvitedBy);

public sealed class InviteRequestValidator : AbstractValidator<InviteRequest>
{
    public InviteRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(User.EmailMaxLength);
        RuleFor(x => x.Role).NotNull().NotEqual(WorkspaceRole.Owner).WithMessage("Nobody can be invited as owner.");
    }
}

public sealed class InvitationTokenRequestValidator : AbstractValidator<InvitationTokenRequest>
{
    public InvitationTokenRequestValidator() => RuleFor(x => x.Token).NotEmpty().MaximumLength(100);
}

public sealed class InvitationService(
    IAppDbContext db, ITenantScope tenant, ICurrentUser currentUser, ITokenService tokens,
    ActivityRecorder activity, TimeProvider clock, ILogger<InvitationService> logger)
{
    private const int ListLimit = 100;

    public async Task<List<InvitationDto>> ListAsync(CancellationToken ct)
    {
        var invitations = await db.WorkspaceInvitations.AsNoTracking().Include(i => i.InvitedBy)
            .OrderByDescending(i => i.CreatedAt).Take(ListLimit).ToListAsync(ct);
        return invitations.ConvertAll(i => ToDto(i, i.InvitedBy.FullName));
    }

    /// <summary>Inviting the same address again replaces the earlier link, which then stops working.</summary>
    public async Task<CreatedInvitationDto> CreateAsync(InviteRequest request, CancellationToken ct)
    {
        var role = request.Role!.Value;
        RequireMayInvite(role);

        var email = User.NormalizeEmail(request.Email);
        if (await db.WorkspaceMembers.AnyAsync(m => m.User.Email == email, ct))
            throw new ConflictException("already_member", "This person is already a member.");

        var now = clock.GetUtcNow();
        var token = tokens.GenerateSecret();
        var invitation = new WorkspaceInvitation(
            tenant.RequireWorkspaceId(), email, role, tokens.HashSecret(token), currentUser.Id, now);

        await db.InTransactionAsync(async () =>
        {
            var open = await db.WorkspaceInvitations.SingleOrDefaultAsync(
                i => i.Email == email && i.AcceptedAt == null && i.RevokedAt == null, ct);
            if (open is not null)
            {
                RequireMayInvite(open.Role); // An admin must not cancel the owner's admin invitation this way.
                open.Revoke(now);
                await db.SaveChangesAsync(ct);
            }

            db.WorkspaceInvitations.Add(invitation);
            activity.Record("invitation.created", AuditSubject.Invitation, invitation.Id, null,
                new ChangeSet().Add("Role", null, (WorkspaceRole?)role));
            activity.Publish(RealtimeKind.Member);
            await NotifyInvitedAsync(invitation, ct);
            await db.SaveChangesAsync(ct);
        }, ct);

        logger.LogInformation("User {ActorId} created invitation {InvitationId} in workspace {WorkspaceId}",
            currentUser.Id, invitation.Id, invitation.WorkspaceId);
        var inviter = await db.Users.Where(u => u.Id == currentUser.Id).Select(u => u.FullName).SingleAsync(ct);
        return new CreatedInvitationDto(ToDto(invitation, inviter), token);
    }

    public async Task RevokeAsync(Guid id, CancellationToken ct)
    {
        var invitation = await db.WorkspaceInvitations.SingleOrDefaultAsync(i => i.Id == id, ct)
            ?? throw new NotFoundException("invitation_not_found", "This invitation does not exist.");
        RequireMayInvite(invitation.Role);
        invitation.Revoke(clock.GetUtcNow());
        activity.Record("invitation.revoked", AuditSubject.Invitation, invitation.Id, null);
        activity.Publish(RealtimeKind.Member);
        await db.SaveChangesAsync(ct);
    }

    public async Task<InvitationPreviewDto> PreviewAsync(string token, CancellationToken ct)
    {
        var invitation = await FindUsableAsync(token, ct);
        return new InvitationPreviewDto(
            invitation.Workspace.Name, invitation.Email, invitation.Role, invitation.InvitedBy.FullName);
    }

    public async Task<WorkspaceDto> AcceptAsync(string token, CancellationToken ct)
    {
        var invitation = await FindUsableAsync(token, ct);
        var email = await db.Users.Where(u => u.Id == currentUser.Id).Select(u => u.Email).SingleOrDefaultAsync(ct);

        // Bound to the address, so a forwarded or leaked link is useless to anyone else.
        if (email != invitation.Email)
            throw new ForbiddenException("invitation_email_mismatch", "This invitation was sent to a different email address.");

        tenant.Enter(invitation.WorkspaceId, invitation.Role);
        if (await db.WorkspaceMembers.AnyAsync(m => m.UserId == currentUser.Id, ct))
            throw new ConflictException("already_member", "You are already a member of this workspace.");

        db.WorkspaceMembers.Add(invitation.Accept(currentUser.Id, clock.GetUtcNow()));
        var name = await db.Users.Where(u => u.Id == currentUser.Id).Select(u => u.FullName).SingleAsync(ct);
        activity.Record("member.joined", AuditSubject.Member, currentUser.Id, name,
            new ChangeSet().Add("Role", null, (WorkspaceRole?)invitation.Role));
        activity.Publish(RealtimeKind.Member);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("User {UserId} joined workspace {WorkspaceId}", currentUser.Id, invitation.WorkspaceId);
        return new WorkspaceDto(
            invitation.WorkspaceId, invitation.Workspace.Name, invitation.Workspace.Slug, invitation.Role);
    }

    private async Task<WorkspaceInvitation> FindUsableAsync(string token, CancellationToken ct)
    {
        var hash = tokens.HashSecret(token);
        var invitation = await db.WorkspaceInvitations.IgnoreQueryFilters([QueryFilters.Tenant])
            .Include(i => i.Workspace).Include(i => i.InvitedBy)
            .SingleOrDefaultAsync(i => i.TokenHash == hash, ct);

        return invitation?.StatusAt(clock.GetUtcNow()) switch
        {
            InvitationStatus.Pending => invitation,
            InvitationStatus.Accepted => throw new GoneException("invitation_used", "This invitation has already been used."),
            InvitationStatus.Revoked => throw new GoneException("invitation_revoked", "This invitation was withdrawn."),
            InvitationStatus.Expired => throw new GoneException("invitation_expired", "This invitation has expired."),
            _ => throw new NotFoundException("invitation_not_found", "This invitation does not exist.")
        };
    }

    /// <summary>
    /// Only announces the invitation. It cannot be accepted from here: addresses are not verified,
    /// so the secret link remains the proof that the right person is joining.
    /// </summary>
    private async Task NotifyInvitedAsync(WorkspaceInvitation invitation, CancellationToken ct)
    {
        var recipient = await db.Users.Where(u => u.Email == invitation.Email).Select(u => (Guid?)u.Id).SingleOrDefaultAsync(ct);
        if (recipient is null)
            return;
        var workspace = await db.Workspaces.Where(w => w.Id == invitation.WorkspaceId).Select(w => w.Name).SingleAsync(ct);
        activity.Notify(new Notification(invitation.WorkspaceId, recipient.Value, currentUser.Id,
            NotificationType.WorkspaceInvited, workspace, invitation.Role.ToString(), null, null,
            $"invitation:{invitation.Id}", clock.GetUtcNow()));
    }

    private void RequireMayInvite(WorkspaceRole role)
    {
        if (!WorkspacePolicy.CanInvite(tenant.RequireRole(), role))
            throw new ForbiddenException("forbidden", "Your role does not allow this.");
    }

    private InvitationDto ToDto(WorkspaceInvitation i, string invitedBy) =>
        new(i.Id, i.Email, i.Role, i.StatusAt(clock.GetUtcNow()), invitedBy, i.CreatedAt, i.ExpiresAt);
}
