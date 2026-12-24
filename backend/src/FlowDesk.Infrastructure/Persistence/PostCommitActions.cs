using FlowDesk.Application.Common;
using FlowDesk.Application.Realtime;
using Microsoft.Extensions.Logging;

namespace FlowDesk.Infrastructure.Persistence;

/// <summary>
/// What happens once a change is safely stored: the cache is invalidated, then clients are told.
/// Neither may fail the request, because the change itself has already succeeded.
/// </summary>
public sealed class PostCommitActions(
    IWorkspaceCache cache, IRealtimePublisher publisher, ILogger<PostCommitActions> logger) : IRealtimeQueue
{
    private readonly List<RealtimeEvent> _events = [];
    private readonly HashSet<Guid> _changedWorkspaces = [];

    public void Add(RealtimeEvent realtimeEvent) => _events.Add(realtimeEvent);

    public void MarkChanged(Guid workspaceId) => _changedWorkspaces.Add(workspaceId);

    public void Discard()
    {
        _events.Clear();
        _changedWorkspaces.Clear();
    }

    public async Task FlushAsync()
    {
        var events = _events.Distinct().ToList();
        var workspaces = _changedWorkspaces.ToList();
        Discard();
        try
        {
            // First, or a client that reacts quickly would be served the old numbers.
            foreach (var workspaceId in workspaces)
                await cache.InvalidateAsync(workspaceId);
            if (events.Count > 0)
                await publisher.PublishAsync(events);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Follow-up after a committed change failed");
        }
    }
}
