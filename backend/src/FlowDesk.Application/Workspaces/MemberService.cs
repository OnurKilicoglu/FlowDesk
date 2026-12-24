using FlowDesk.Application.Activity;
using FlowDesk.Application.Common;
using FlowDesk.Application.Realtime;
using FlowDesk.Domain.Auditing;
using FlowDesk.Domain.Workspaces;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FlowDesk.Application.Workspaces;

public sealed record MemberDto(Guid UserId, string FullName, string Email, WorkspaceRole Role, DateTimeOffset JoinedAt);

// Nullable, so a missing role is an error instead of silently becoming the default.
public sealed record ChangeRoleRequest(WorkspaceRole? Role);

public sealed record TransferOwnershipRequest(Guid UserId);

public sealed class ChangeRoleRequestValidator : AbstractValidator<ChangeRoleRequest>
{
    public ChangeRoleRequestValidator() =>
        RuleFor(x => x.Role).NotNull().NotEqual(WorkspaceRole.Owner)
            .WithMessage("Use the ownership transfer to appoint an owner.");
}

public sealed class MemberService(
    IAppDbContext db, ITenantContext tenant, ICurrentUser currentUser, ActivityRecorder activity,
    TimeProvider clock, ILogger<MemberService> logger)
{
    public Task<List<MemberDto>> ListAsync(CancellationToken ct) =>
        db.WorkspaceMembers
            .OrderBy(m => m.User.FullName).ThenBy(m => m.UserId)
            .Select(m => new MemberDto(m.UserId, m.User.FullName, m.User.Email, m.Role, m.JoinedAt))
            .ToListAsync(ct);

    public async Task ChangeRoleAsync(Guid userId, WorkspaceRole role, CancellationToken ct)
    {
        var member = await FindAsync(userId, ct);
        if (member.Role == WorkspaceRole.Owner)
            throw OwnerMustTransfer();
        if (!WorkspacePolicy.CanChangeRole(tenant.RequireRole(), member.Role, role))
            throw Forbidden();

        var changes = new ChangeSet().Add("Role", member.Role, role);
        if (changes.IsEmpty)
            return;
        member.ChangeRole(role);
        activity.Record("member.role_changed", AuditSubject.Member, userId, member.User.FullName, changes);
        activity.Publish(RealtimeKind.Member);
        await RevokeExcessInvitationsAsync(userId, role, ct);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("User {ActorId} made {UserId} {Role} in workspace {WorkspaceId}",
            currentUser.Id, userId, role, tenant.WorkspaceId);
    }

    /// <summary>Removes someone else, or lets the current user leave.</summary>
    public async Task RemoveAsync(Guid userId, CancellationToken ct)
    {
        var member = await FindAsync(userId, ct);
        if (member.Role == WorkspaceRole.Owner && (userId == currentUser.Id || tenant.Role == WorkspaceRole.Owner))
            throw OwnerMustTransfer();
        if (userId != currentUser.Id && !WorkspacePolicy.CanRemove(tenant.RequireRole(), member.Role))
            throw Forbidden();

        if (await db.Projects.AnyAsync(p => p.OwnerId == userId, ct))
            throw new ConflictException("leads_projects", "This person leads projects. Choose another lead for them first.");

        foreach (var task in await db.Tasks.Where(t => t.AssigneeId == userId).ToListAsync(ct))
            task.Unassign(clock.GetUtcNow());
        db.WorkspaceMembers.Remove(member);
        activity.Record(
            userId == currentUser.Id ? "member.left" : "member.removed", AuditSubject.Member, userId, member.User.FullName);
        activity.RevokeAccess(userId);
        activity.Publish(RealtimeKind.Member);
        activity.Publish(RealtimeKind.Project); // Their tasks are unassigned and teams are smaller.
        await RevokeExcessInvitationsAsync(userId, null, ct);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("User {ActorId} removed {UserId} from workspace {WorkspaceId}",
            currentUser.Id, userId, tenant.WorkspaceId);
    }

    public async Task TransferOwnershipAsync(Guid userId, CancellationToken ct)
    {
        if (userId == currentUser.Id)
            throw FieldError.For(nameof(TransferOwnershipRequest.UserId), "You already own this workspace.");

        var owner = await FindAsync(currentUser.Id, ct);
        var successor = await FindAsync(userId, ct);

        // Two saves, because the single-owner index is checked after every statement.
        await db.InTransactionAsync(async () =>
        {
            owner.StepDownAsOwner();
            await db.SaveChangesAsync(ct);
            successor.TakeOwnership();
            activity.Record("member.ownership_transferred", AuditSubject.Member, userId, successor.User.FullName);
            activity.Publish(RealtimeKind.Member);
            await db.SaveChangesAsync(ct);
        }, ct);
        logger.LogInformation("User {ActorId} transferred workspace {WorkspaceId} to {UserId}",
            currentUser.Id, tenant.WorkspaceId, userId);
    }

    /// <summary>Links sent by someone who lost the right to send them must stop working too.</summary>
    private async Task RevokeExcessInvitationsAsync(Guid inviterId, WorkspaceRole? newRole, CancellationToken ct)
    {
        var open = await db.WorkspaceInvitations
            .Where(i => i.InvitedById == inviterId && i.AcceptedAt == null && i.RevokedAt == null)
            .ToListAsync(ct);
        foreach (var invitation in open)
        {
            if (newRole is null || !WorkspacePolicy.CanInvite(newRole.Value, invitation.Role))
                invitation.Revoke(clock.GetUtcNow());
        }
    }

    private async Task<WorkspaceMember> FindAsync(Guid userId, CancellationToken ct) =>
        await db.WorkspaceMembers.Include(m => m.User).SingleOrDefaultAsync(m => m.UserId == userId, ct)
        ?? throw new NotFoundException("member_not_found", "This person is not a member of the workspace.");

    private static ConflictException OwnerMustTransfer() =>
        new("owner_required", "A workspace needs an owner. Transfer ownership first.");

    private static ForbiddenException Forbidden() =>
        new("forbidden", "Your role does not allow this.");
}
