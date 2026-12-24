namespace FlowDesk.Application.Common;

/// <summary>
/// Caches results that are the same for everyone in a workspace. Any change to the workspace
/// invalidates all of its entries. Without Redis every call simply computes the value.
/// </summary>
public interface IWorkspaceCache
{
    Task<T> GetOrCreateAsync<T>(Guid workspaceId, string key, Func<Task<T>> create);
    Task InvalidateAsync(Guid workspaceId);
}
