using FlowDesk.Application.Common;
using FlowDesk.Application.Realtime;
using FlowDesk.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace FlowDesk.Application.Notifications;

public sealed class NotificationQuery : PagedQuery
{
    public bool Unread { get; init; }
}

public sealed class NotificationQueryValidator : PagedQueryValidator<NotificationQuery>;

public sealed record NotificationDto(
    Guid Id, NotificationType Type, string WorkspaceName, string WorkspaceSlug, string? ActorName, string Subject,
    string? Detail, Guid? ProjectId, Guid? TaskId, int Occurrences, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt);

public sealed record UnreadCountDto(int Count);

/// <summary>
/// A person's notifications from all of their workspaces. This crosses tenants on purpose, so
/// every query is bound to the caller and, except for invitations, to a current membership:
/// whoever loses access to a workspace also loses its notifications.
/// </summary>
public sealed class NotificationService(
    IAppDbContext db, ICurrentUser currentUser, IRealtimeQueue realtime, TimeProvider clock)
{
    private IQueryable<Notification> Mine()
    {
        var me = currentUser.Id;
        return db.Notifications.IgnoreQueryFilters([QueryFilters.Tenant])
            .Where(n => n.RecipientId == me && (n.Type == NotificationType.WorkspaceInvited
                || db.WorkspaceMembers.Any(m => m.WorkspaceId == n.WorkspaceId && m.UserId == me)));
    }

    public Task<PagedResult<NotificationDto>> ListAsync(NotificationQuery query, CancellationToken ct) =>
        Mine().Where(n => !query.Unread || n.ReadAt == null)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Select(n => new NotificationDto(
                n.Id, n.Type, n.Workspace.Name, n.Workspace.Slug, n.Actor != null ? n.Actor.FullName : null, n.Subject,
                n.Detail, n.ProjectId, n.TaskId, n.Occurrences, n.CreatedAt, n.ReadAt))
            .ToPageAsync(query, ct);

    public async Task<UnreadCountDto> CountUnreadAsync(CancellationToken ct) =>
        new(await Mine().CountAsync(n => n.ReadAt == null, ct));

    public async Task MarkReadAsync(Guid id, CancellationToken ct)
    {
        if (!await Mine().AnyAsync(n => n.Id == id, ct))
            throw new NotFoundException("notification_not_found", "This notification does not exist.");
        await MarkAsync(Mine().Where(n => n.Id == id), ct);
    }

    public Task MarkAllReadAsync(CancellationToken ct) => MarkAsync(Mine(), ct);

    private async Task MarkAsync(IQueryable<Notification> notifications, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await notifications.Where(n => n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), ct);
        // Keeps the bell in the person's other tabs in step.
        realtime.Add(new RealtimeEvent(RealtimeKind.Notification, UserId: currentUser.Id));
        await realtime.FlushAsync();
    }
}
