using FlowDesk.Application.Activity;
using FlowDesk.Application.Common;
using FlowDesk.Application.Realtime;
using FlowDesk.Domain.Auditing;
using FlowDesk.Domain.Workspaces;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FlowDesk.Application.Workspaces;

public sealed record WorkspaceDto(Guid Id, string Name, string Slug, WorkspaceRole Role);

public sealed record SaveWorkspaceRequest(string Name);

public sealed class SaveWorkspaceRequestValidator : AbstractValidator<SaveWorkspaceRequest>
{
    public SaveWorkspaceRequestValidator() =>
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Workspace.NameMaxLength);
}

public sealed class WorkspaceService(
    IAppDbContext db, ITenantScope tenant, ICurrentUser currentUser, ActivityRecorder activity,
    TimeProvider clock, ILogger<WorkspaceService> logger)
{
    /// <summary>
    /// The only gate into a tenant. The id comes from the client and proves nothing; the
    /// membership row does. It is read on every request, so revocation is immediate.
    /// </summary>
    public async Task EnterAsync(Guid workspaceId, CancellationToken ct)
    {
        if (tenant.WorkspaceId == workspaceId)
            return;

        var role = await FindRoleAsync(currentUser.Id, workspaceId, ct);

        // Same answer whether it does not exist or is someone else's, so ids cannot be probed.
        if (role is null)
            throw new NotFoundException("workspace_not_found", "This workspace does not exist or you are not a member.");
        tenant.Enter(workspaceId, role.Value);
    }

    public async Task<bool> IsMemberAsync(Guid userId, Guid workspaceId, CancellationToken ct) =>
        await FindRoleAsync(userId, workspaceId, ct) is not null;

    private Task<WorkspaceRole?> FindRoleAsync(Guid userId, Guid workspaceId, CancellationToken ct) =>
        db.WorkspaceMembers.IgnoreQueryFilters([QueryFilters.Tenant])
            .Where(m => m.WorkspaceId == workspaceId && m.UserId == userId)
            .Select(m => (WorkspaceRole?)m.Role)
            .SingleOrDefaultAsync(ct);

    public Task<List<WorkspaceDto>> ListMineAsync(CancellationToken ct) =>
        db.WorkspaceMembers.IgnoreQueryFilters([QueryFilters.Tenant])
            .Where(m => m.UserId == currentUser.Id)
            .OrderBy(m => m.Workspace.Name).ThenBy(m => m.WorkspaceId)
            .Select(m => new WorkspaceDto(m.WorkspaceId, m.Workspace.Name, m.Workspace.Slug, m.Role))
            .ToListAsync(ct);

    public async Task<WorkspaceDto> CreateAsync(SaveWorkspaceRequest request, CancellationToken ct)
    {
        var workspace = Workspace.Create(
            request.Name, WorkspaceSlug.NewFor(request.Name), currentUser.Id, clock.GetUtcNow());
        tenant.Enter(workspace.Id, WorkspaceRole.Owner);
        db.Workspaces.Add(workspace);
        activity.Record("workspace.created", AuditSubject.Workspace, workspace.Id, workspace.Name);

        // One SaveChanges is one transaction: the workspace and its owner exist together or not at all.
        await db.SaveChangesAsync(ct);
        logger.LogInformation("User {UserId} created workspace {WorkspaceId}", currentUser.Id, workspace.Id);
        return ToDto(workspace);
    }

    public async Task<WorkspaceDto> GetAsync(CancellationToken ct) => ToDto(await LoadAsync(ct));

    public async Task<WorkspaceDto> RenameAsync(SaveWorkspaceRequest request, CancellationToken ct)
    {
        // The slug stays as it is, so existing links keep working.
        var workspace = await LoadAsync(ct);
        var changes = new ChangeSet().Add("Name", workspace.Name, request.Name.Trim());
        workspace.Rename(request.Name);
        if (!changes.IsEmpty)
            activity.Record("workspace.updated", AuditSubject.Workspace, workspace.Id, workspace.Name, changes);
        activity.Publish(RealtimeKind.Member);
        await db.SaveChangesAsync(ct);
        return ToDto(workspace);
    }

    private Task<Workspace> LoadAsync(CancellationToken ct)
    {
        var id = tenant.RequireWorkspaceId();
        return db.Workspaces.SingleAsync(w => w.Id == id, ct);
    }

    private WorkspaceDto ToDto(Workspace workspace) =>
        new(workspace.Id, workspace.Name, workspace.Slug, tenant.RequireRole());
}
