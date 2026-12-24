using FlowDesk.Application.Realtime;
using FlowDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FlowDesk.Infrastructure.Notifications;

/// <summary>
/// Reminds assignees of open tasks due today or tomorrow, once per task and due date. A single
/// statement covers all workspaces; the unique key makes repeated or parallel runs harmless.
/// </summary>
public sealed class DueSoonScanner(AppDbContext db, IRealtimeQueue realtime, TimeProvider clock)
{
    public async Task<int> RunAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var recipients = await db.Database.SqlQuery<Guid>(
            $"""
             INSERT INTO notifications (id, workspace_id, recipient_id, type, subject, detail, project_id, task_id,
                                        occurrences, dedup_key, created_at)
             SELECT gen_random_uuid(), t.workspace_id, t.assignee_id, 'TaskDueSoon', t.title, t.due_date::text,
                    t.project_id, t.id, 1, 'due:' || t.id || ':' || t.due_date, {now}
             FROM tasks t JOIN projects p ON p.id = t.project_id
             WHERE t.assignee_id IS NOT NULL AND t.archived_at IS NULL AND t.completed_at IS NULL
               AND t.due_date BETWEEN {today} AND {today.AddDays(1)}
               AND p.status NOT IN ('Completed', 'Cancelled')
             ON CONFLICT (recipient_id, dedup_key) WHERE dedup_key IS NOT NULL DO NOTHING
             RETURNING recipient_id AS "Value"
             """).ToListAsync(ct);

        foreach (var recipient in recipients.Distinct())
            realtime.Add(new RealtimeEvent(RealtimeKind.Notification, UserId: recipient));
        await realtime.FlushAsync();
        return recipients.Count;
    }
}

public sealed class DueSoonWorker(
    IServiceScopeFactory scopes, IConfiguration configuration, ILogger<DueSoonWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Notifications:DueSoonScan", true))
            return;

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<DueSoonScanner>().RunAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Scan for due tasks failed; it runs again later");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
