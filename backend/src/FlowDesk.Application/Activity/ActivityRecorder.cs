using System.Globalization;
using System.Text.Json;
using FlowDesk.Application.Common;
using FlowDesk.Application.Realtime;
using FlowDesk.Domain.Auditing;
using FlowDesk.Domain.Notifications;
using FlowDesk.Domain.Tasks;

namespace FlowDesk.Application.Activity;

/// <summary>One changed field. From and To stay empty for personal data and long texts.</summary>
public sealed record FieldChange(string Field, string? From = null, string? To = null);

/// <summary>Builds the list of fields that really changed.</summary>
public sealed class ChangeSet
{
    private readonly List<FieldChange> _changes = [];

    public IReadOnlyList<FieldChange> Items => _changes;
    public bool IsEmpty => _changes.Count == 0;

    public ChangeSet Add<T>(string field, T from, T to)
    {
        if (!EqualityComparer<T>.Default.Equals(from, to))
            _changes.Add(new FieldChange(field, Text(from), Text(to)));
        return this;
    }

    /// <summary>Records that a field changed without keeping its content.</summary>
    public ChangeSet AddHidden<T>(string field, T from, T to)
    {
        if (!EqualityComparer<T>.Default.Equals(from, to))
            _changes.Add(new FieldChange(field));
        return this;
    }

    private static string? Text<T>(T value) => value switch
    {
        null => null,
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()
    };
}

/// <summary>
/// Writes history and notifications next to the change that caused them. Everything is saved
/// by the same transaction, so there is never a change without its record or the reverse.
/// </summary>
public sealed class ActivityRecorder(
    IAppDbContext db, ITenantContext tenant, ICurrentUser currentUser, IRealtimeQueue realtime, TimeProvider clock)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Record(
        string action, AuditSubject entityType, Guid entityId, string? name,
        ChangeSet? changes = null, Guid? projectId = null) =>
        db.AuditLogs.Add(new AuditLog(
            tenant.RequireWorkspaceId(), currentUser.Id, action, entityType, entityId, name, projectId,
            JsonSerializer.Serialize(changes?.Items ?? [], Json), clock.GetUtcNow()));

    /// <summary>Tells people about a task. Nobody is notified about what they did themselves.</summary>
    public void NotifyAboutTask(NotificationType type, TaskItem task, IEnumerable<Guid?> recipients, string? detail = null)
    {
        foreach (var recipient in recipients.OfType<Guid>().Distinct().Where(id => id != currentUser.Id))
        {
            Notify(new Notification(task.WorkspaceId, recipient, currentUser.Id, type, task.Title, detail,
                task.ProjectId, task.Id, null, clock.GetUtcNow()));
        }
    }

    public void Notify(Notification notification)
    {
        db.AddNotification(notification);
        realtime.Add(new RealtimeEvent(RealtimeKind.Notification, UserId: notification.RecipientId));
    }

    public void Publish(RealtimeKind kind, Guid? projectId = null, Guid? taskId = null) =>
        realtime.Add(new RealtimeEvent(kind, tenant.RequireWorkspaceId(), ProjectId: projectId, TaskId: taskId));

    public void RevokeAccess(Guid userId) =>
        realtime.Add(new RealtimeEvent(RealtimeKind.AccessRevoked, tenant.RequireWorkspaceId(), userId));
}
