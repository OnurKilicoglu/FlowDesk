using System.Text.RegularExpressions;
using FlowDesk.Application.Common;
using FlowDesk.Application.Projects;
using FlowDesk.Domain.Common;
using FlowDesk.Domain.Projects;
using FlowDesk.Domain.Tasks;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace FlowDesk.Application.Dashboard;

public sealed class DashboardQuery
{
    /// <summary>Length of the period in days, today included: 7, 30 or 90.</summary>
    public int Days { get; init; } = 30;

    /// <summary>IANA name such as Europe/Istanbul. Decides where a day begins and what is overdue.</summary>
    public string TimeZone { get; init; } = "UTC";
}

public sealed partial class DashboardQueryValidator : AbstractValidator<DashboardQuery>
{
    public DashboardQueryValidator()
    {
        RuleFor(x => x.Days).Must(d => d is 7 or 30 or 90).WithMessage("Choose 7, 30 or 90 days.");
        RuleFor(x => x.TimeZone).NotEmpty().MaximumLength(64).Matches(TimeZoneName());
    }

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_+/-]*$")]
    private static partial Regex TimeZoneName();
}

/// <summary>Local dates and the instants at which the period and the one before it begin.</summary>
public sealed record Period(DateOnly Today, DateTimeOffset From, DateTimeOffset PreviousFrom);

public sealed record DailyCount(DateOnly Day, int Count);

public sealed record ProjectStatusCount(ProjectStatus Status, int Count);

public sealed record PriorityCount(Priority Priority, int Count);

public sealed record WorkloadDto(PersonDto? Person, int Open, int Overdue);

public sealed record DeadlineDto(
    Guid TaskId, string Title, Guid ProjectId, string ProjectName, string? AssigneeName, DateOnly DueDate, Priority Priority);

public sealed record AttentionDto(Guid ProjectId, string Name, DateOnly? DueDate, bool IsLate, int OverdueTasks, int Progress);

public sealed record DashboardDto(
    int Days, DateOnly Today,
    int Customers, int ActiveProjects, int CompletedProjects, int ProjectCompletionRate,
    int Tasks, int DoneTasks, int OverdueTasks,
    int CompletedInPeriod, int CompletedInPreviousPeriod, int CreatedInPeriod,
    IReadOnlyList<DailyCount> Completions, IReadOnlyList<ProjectStatusCount> ProjectsByStatus,
    IReadOnlyList<PriorityCount> OpenTasksByPriority, IReadOnlyList<WorkloadDto> Workload,
    IReadOnlyList<DeadlineDto> Deadlines, IReadOnlyList<AttentionDto> Attention);

/// <summary>
/// The rules behind the numbers, also explained in docs/architecture.md:
/// archived customers and tasks, and tasks of cancelled projects, never count. "Overdue" means
/// not done and due before today. "Completed in the period" means done now and finished within it.
/// The database does all counting; the number of queries does not depend on the amount of data.
/// </summary>
public sealed class DashboardService(IAppDbContext db, ITenantContext tenant, IWorkspaceCache cache, TimeProvider clock)
{
    private const int DeadlineDays = 14;
    private const int ListLength = 6;

    public Task<DashboardDto> GetAsync(DashboardQuery query, CancellationToken ct) =>
        // Everyone in a workspace may read all of its projects, so one result serves them all.
        cache.GetOrCreateAsync(
            tenant.RequireWorkspaceId(), $"dashboard:{query.Days}:{query.TimeZone}", () => ComputeAsync(query, ct));

    private async Task<DashboardDto> ComputeAsync(DashboardQuery query, CancellationToken ct)
    {
        var period = await db.GetPeriodAsync(query.TimeZone, query.Days, clock.GetUtcNow(), ct)
            ?? throw FieldError.For(nameof(DashboardQuery.TimeZone), "Unknown time zone.");
        var (today, from, previousFrom) = period;
        var tasks = db.Tasks.Where(t => t.ArchivedAt == null && t.Project.Status != ProjectStatus.Cancelled);
        var open = tasks.Where(t => t.Status != TaskItemStatus.Done);

        var customers = await db.Customers.CountAsync(c => c.ArchivedAt == null, ct);
        var byStatus = await db.Projects.GroupBy(p => p.Status)
            .Select(g => new ProjectStatusCount(g.Key, g.Count())).ToListAsync(ct);
        int ProjectsIn(ProjectStatus status) => byStatus.SingleOrDefault(s => s.Status == status)?.Count ?? 0;

        var totals = await tasks.GroupBy(_ => 1).Select(g => new
        {
            All = g.Count(),
            Done = g.Count(t => t.Status == TaskItemStatus.Done),
            Overdue = g.Count(t => t.Status != TaskItemStatus.Done && t.DueDate < today),
            Previous = g.Count(t => t.Status == TaskItemStatus.Done && t.CompletedAt >= previousFrom && t.CompletedAt < from),
            Created = g.Count(t => t.CreatedAt >= from)
        }).SingleOrDefaultAsync(ct);

        var completions = await tasks.Where(t => t.Status == TaskItemStatus.Done && t.CompletedAt >= from)
            .GroupBy(t => LocalTime.DayOf(t.CompletedAt!.Value, query.TimeZone))
            .Select(g => new DailyCount(g.Key, g.Count())).ToListAsync(ct);
        var perDay = completions.ToDictionary(c => c.Day, c => c.Count);

        var priorities = await open.GroupBy(t => t.Priority)
            .Select(g => new PriorityCount(g.Key, g.Count())).ToListAsync(ct);

        var perPerson = await open.GroupBy(t => t.AssigneeId)
            .Select(g => new { UserId = g.Key, Open = g.Count(), Overdue = g.Count(t => t.DueDate < today) })
            .ToListAsync(ct);
        var members = await db.WorkspaceMembers.Select(m => new PersonDto(m.UserId, m.User.FullName)).ToListAsync(ct);
        var workload = members
            .Select(m => (Person: (PersonDto?)m, Load: perPerson.SingleOrDefault(p => p.UserId == m.Id)))
            .Append((null, perPerson.SingleOrDefault(p => p.UserId == null)))
            .Where(w => w.Person is not null || w.Load is not null)
            .Select(w => new WorkloadDto(w.Person, w.Load?.Open ?? 0, w.Load?.Overdue ?? 0))
            .OrderBy(w => w.Person is null).ThenByDescending(w => w.Open)
            .ThenBy(w => w.Person?.FullName, StringComparer.OrdinalIgnoreCase).ToList();

        var until = today.AddDays(DeadlineDays);
        var deadlines = await open.Where(t => t.DueDate >= today && t.DueDate <= until)
            .OrderBy(t => t.DueDate).ThenBy(t => t.Id).Take(ListLength)
            .Select(t => new DeadlineDto(t.Id, t.Title, t.ProjectId, t.Project.Name,
                t.Assignee != null ? t.Assignee.User.FullName : null, t.DueDate!.Value, t.Priority))
            .ToListAsync(ct);

        var attention = await db.Projects
            .Where(p => p.Status == ProjectStatus.Active || p.Status == ProjectStatus.Planned || p.Status == ProjectStatus.OnHold)
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.DueDate,
                Total = db.Tasks.Count(t => t.ProjectId == p.Id && t.ArchivedAt == null),
                Done = db.Tasks.Count(t => t.ProjectId == p.Id && t.ArchivedAt == null && t.Status == TaskItemStatus.Done),
                Overdue = db.Tasks.Count(t => t.ProjectId == p.Id && t.ArchivedAt == null
                                              && t.Status != TaskItemStatus.Done && t.DueDate < today)
            })
            .Where(p => p.DueDate < today || p.Overdue > 0)
            .OrderByDescending(p => p.DueDate < today).ThenByDescending(p => p.Overdue).ThenBy(p => p.Id)
            .Take(ListLength).ToListAsync(ct);

        var counted = byStatus.Sum(s => s.Count) - ProjectsIn(ProjectStatus.Cancelled);
        return new DashboardDto(
            query.Days, today, customers,
            ProjectsIn(ProjectStatus.Active), ProjectsIn(ProjectStatus.Completed),
            counted == 0 ? 0 : 100 * ProjectsIn(ProjectStatus.Completed) / counted,
            totals?.All ?? 0, totals?.Done ?? 0, totals?.Overdue ?? 0,
            completions.Sum(c => c.Count), totals?.Previous ?? 0, totals?.Created ?? 0,
            [.. Enumerable.Range(0, query.Days).Select(i => today.AddDays(i - query.Days + 1))
                .Select(day => new DailyCount(day, perDay.GetValueOrDefault(day)))],
            [.. Enum.GetValues<ProjectStatus>().Select(s => new ProjectStatusCount(s, ProjectsIn(s)))],
            [.. Enum.GetValues<Priority>().Reverse().Select(p =>
                new PriorityCount(p, priorities.SingleOrDefault(x => x.Priority == p)?.Count ?? 0))],
            workload, deadlines,
            [.. attention.Select(p => new AttentionDto(p.Id, p.Name, p.DueDate, p.DueDate < today, p.Overdue,
                new TaskStats(p.Total, 0, 0, 0, p.Done, p.Overdue).Progress))]);
    }
}
