using System.Collections.Concurrent;
using FlowDesk.Application.Realtime;
using FlowDesk.Application.Workspaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FlowDesk.API.Realtime;

/// <summary>Which workspace each open connection listens to, so that access can be withdrawn.</summary>
public sealed class ConnectionRegistry
{
    private readonly ConcurrentDictionary<string, (Guid UserId, Guid WorkspaceId)> _connections = new();

    public (Guid UserId, Guid WorkspaceId)? Find(string connectionId) =>
        _connections.TryGetValue(connectionId, out var entry) ? entry : null;

    public void Set(string connectionId, Guid userId, Guid workspaceId) =>
        _connections[connectionId] = (userId, workspaceId);

    public void Remove(string connectionId) => _connections.TryRemove(connectionId, out _);

    public IReadOnlyList<string> Of(Guid userId, Guid workspaceId) =>
        [.. _connections.Where(c => c.Value == (userId, workspaceId)).Select(c => c.Key)];
}

/// <summary>
/// Clients only listen. A connection follows its user's notifications and at most one workspace,
/// which it can join only as a member. The connection ends when its access token expires.
/// </summary>
[Authorize]
public sealed class WorkspaceHub(WorkspaceService workspaces, ConnectionRegistry registry) : Hub
{
    public const string Path = "/hubs/workspace";
    public const string EventMethod = "changed";

    public static string WorkspaceGroup(Guid id) => $"workspace:{id}";
    public static string UserGroup(Guid id) => $"user:{id}";

    private Guid UserId => Guid.Parse(Context.User!.FindFirst(JwtRegisteredClaimNames.Sub)!.Value);

    public override Task OnConnectedAsync() =>
        Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(UserId));

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        registry.Remove(Context.ConnectionId);
        return Task.CompletedTask;
    }

    /// <summary>Follows a workspace instead of the previous one. False when the user is not a member.</summary>
    public async Task<bool> Join(Guid workspaceId)
    {
        await Leave();
        if (!await workspaces.IsMemberAsync(UserId, workspaceId, Context.ConnectionAborted))
            return false;

        registry.Set(Context.ConnectionId, UserId, workspaceId);
        await Groups.AddToGroupAsync(Context.ConnectionId, WorkspaceGroup(workspaceId));

        // Someone removed between the check and the registration would otherwise stay subscribed.
        if (await workspaces.IsMemberAsync(UserId, workspaceId, Context.ConnectionAborted))
            return true;
        await Leave();
        return false;
    }

    public async Task Leave()
    {
        if (registry.Find(Context.ConnectionId) is not { } current)
            return;
        registry.Remove(Context.ConnectionId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, WorkspaceGroup(current.WorkspaceId));
    }
}

/// <summary>What a client receives. <c>Origin</c> lets the tab that caused a change ignore the echo.</summary>
public sealed record ClientEvent(RealtimeKind Kind, Guid? WorkspaceId, Guid? ProjectId, Guid? TaskId, Guid? Origin);

internal sealed class SignalRPublisher(
    IHubContext<WorkspaceHub> hub, ConnectionRegistry registry, IHttpContextAccessor accessor) : IRealtimePublisher
{
    public const string OriginHeader = "X-Client-Id";

    public async Task PublishAsync(IReadOnlyCollection<RealtimeEvent> events)
    {
        // Withdraw access first, so nothing else in this batch reaches a removed member.
        foreach (var e in events.Where(e => e.Kind == RealtimeKind.AccessRevoked))
        {
            foreach (var connection in registry.Of(e.UserId!.Value, e.WorkspaceId!.Value))
            {
                registry.Remove(connection);
                await hub.Groups.RemoveFromGroupAsync(connection, WorkspaceHub.WorkspaceGroup(e.WorkspaceId.Value));
            }
        }

        var origin = Guid.TryParse(accessor.HttpContext?.Request.Headers[OriginHeader], out var id) ? id : (Guid?)null;
        foreach (var e in events)
        {
            var group = e.UserId is { } userId
                ? WorkspaceHub.UserGroup(userId)
                : WorkspaceHub.WorkspaceGroup(e.WorkspaceId!.Value);
            await hub.Clients.Group(group).SendAsync(
                WorkspaceHub.EventMethod, new ClientEvent(e.Kind, e.WorkspaceId, e.ProjectId, e.TaskId, origin));
        }
    }
}
