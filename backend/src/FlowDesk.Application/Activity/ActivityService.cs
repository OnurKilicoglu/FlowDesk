using System.Text.Json;
using FlowDesk.Application.Common;
using FlowDesk.Application.Projects;
using FlowDesk.Domain.Auditing;
using Microsoft.EntityFrameworkCore;

namespace FlowDesk.Application.Activity;

public sealed class ActivityQuery : PagedQuery
{
    public AuditSubject? EntityType { get; init; }
    public Guid? EntityId { get; init; }
    public Guid? ActorId { get; init; }
    public DateTimeOffset? From { get; init; }
    public DateTimeOffset? To { get; init; }
}

public sealed class ActivityQueryValidator : PagedQueryValidator<ActivityQuery>;

public sealed record ActivityDto(
    Guid Id, string Action, AuditSubject EntityType, Guid EntityId, string? Name, Guid? ProjectId,
    PersonDto Actor, IReadOnlyList<FieldChange> Changes, DateTimeOffset OccurredAt);

/// <summary>Reads the history. There is no way to change or delete it, here or in the database.</summary>
public sealed class ActivityService(IAppDbContext db, ITenantContext tenant)
{
    public async Task<PagedResult<ActivityDto>> ListAsync(ActivityQuery query, CancellationToken ct)
    {
        var visible = AuditPolicy.VisibleTo(tenant.RequireRole());
        var entries = db.AuditLogs.AsNoTracking().Where(a => visible.Contains(a.EntityType));
        if (query.EntityType is { } entityType)
            entries = entries.Where(a => a.EntityType == entityType);
        if (query.EntityId is { } entityId)
            entries = entries.Where(a => a.EntityId == entityId);
        if (query.ActorId is { } actorId)
            entries = entries.Where(a => a.ActorId == actorId);
        if (query.From is { } from)
            entries = entries.Where(a => a.OccurredAt >= from.ToUniversalTime());
        if (query.To is { } to)
            entries = entries.Where(a => a.OccurredAt < to.ToUniversalTime());
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            entries = entries.Where(a => TextSearch.Fold((a.Name ?? "") + " " + a.Actor.FullName)
                .Contains(TextSearch.Fold(term)));
        }

        var page = await entries.OrderByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id)
            .Select(a => new
            {
                a.Id,
                a.Action,
                a.EntityType,
                a.EntityId,
                a.Name,
                a.ProjectId,
                Actor = new PersonDto(a.ActorId, a.Actor.FullName),
                a.Changes,
                a.OccurredAt
            })
            .ToPageAsync(query, ct);
        return new PagedResult<ActivityDto>(
            [.. page.Items.Select(a => new ActivityDto(a.Id, a.Action, a.EntityType, a.EntityId, a.Name, a.ProjectId, a.Actor,
                JsonSerializer.Deserialize<List<FieldChange>>(a.Changes, ActivityRecorder.Json) ?? [], a.OccurredAt))],
            page.Total, page.Page, page.PageSize);
    }
}
