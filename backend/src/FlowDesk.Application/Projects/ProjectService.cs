using FlowDesk.Application.Activity;
using FlowDesk.Application.Common;
using FlowDesk.Application.Realtime;
using FlowDesk.Domain.Auditing;
using FlowDesk.Domain.Projects;
using FlowDesk.Domain.Tasks;
using Microsoft.EntityFrameworkCore;

namespace FlowDesk.Application.Projects;

public sealed class ProjectService(
    IAppDbContext db, ITenantContext tenant, ICurrentUser currentUser, ActivityRecorder activity, TimeProvider clock)
{
    public Task<PagedResult<ProjectListItem>> ListAsync(ProjectQuery query, CancellationToken ct)
    {
        var projects = db.Projects.AsNoTracking();
        if (query.Status is { } status)
            projects = projects.Where(p => p.Status == status);
        if (query.Priority is { } priority)
            projects = projects.Where(p => p.Priority == priority);
        if (query.CustomerId is { } customerId)
            projects = projects.Where(p => p.CustomerId == customerId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            projects = projects.Where(p =>
                TextSearch.Fold(p.Name + " " + (p.Customer != null ? p.Customer.CompanyName : ""))
                    .Contains(TextSearch.Fold(term)));
        }

        // Projects without a due date come last in either direction.
        var sorted = (query.Sort, query.Descending) switch
        {
            (ProjectSort.DueDate, false) => projects.OrderBy(p => p.DueDate == null).ThenBy(p => p.DueDate).ThenBy(p => p.Id),
            (ProjectSort.DueDate, true) =>
                projects.OrderBy(p => p.DueDate == null).ThenByDescending(p => p.DueDate).ThenBy(p => p.Id),
            (ProjectSort.CreatedAt, false) => projects.OrderBy(p => p.CreatedAt).ThenBy(p => p.Id),
            (ProjectSort.CreatedAt, true) => projects.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id),
            (_, true) => projects.OrderByDescending(p => TextSearch.Fold(p.Name)).ThenBy(p => p.Id),
            _ => projects.OrderBy(p => TextSearch.Fold(p.Name)).ThenBy(p => p.Id)
        };

        var today = ResolveToday(query.Today, clock);
        var tasks = db.Tasks.Where(t => t.ArchivedAt == null);
        return sorted.Select(p => new ProjectListItem(
                p.Id, p.Name, p.CustomerId, p.Customer != null ? p.Customer.CompanyName : null,
                new PersonDto(p.OwnerId, p.Owner.User.FullName), p.Team.Count,
                p.StartDate, p.DueDate, p.Priority, p.Status,
                new TaskStats(
                    tasks.Count(t => t.ProjectId == p.Id),
                    tasks.Count(t => t.ProjectId == p.Id && t.Status == TaskItemStatus.ToDo),
                    tasks.Count(t => t.ProjectId == p.Id && t.Status == TaskItemStatus.InProgress),
                    tasks.Count(t => t.ProjectId == p.Id && t.Status == TaskItemStatus.Review),
                    tasks.Count(t => t.ProjectId == p.Id && t.Status == TaskItemStatus.Done),
                    tasks.Count(t => t.ProjectId == p.Id && t.Status != TaskItemStatus.Done && t.DueDate < today))))
            .ToPageAsync(query, ct);
    }

    public async Task<ProjectDto> GetAsync(Guid id, DateOnly? clientToday, CancellationToken ct)
    {
        var project = await db.Projects.AsNoTracking()
            .Include(p => p.Customer).Include(p => p.Owner.User)
            .Include(p => p.Team).ThenInclude(m => m.Member.User)
            .SingleOrDefaultAsync(p => p.Id == id, ct) ?? throw NotFound();

        var today = ResolveToday(clientToday, clock);
        var counts = await db.Tasks.Where(t => t.ProjectId == id && t.ArchivedAt == null)
            .GroupBy(t => t.Status)
            .Select(g => new
            {
                Status = g.Key,
                Count = g.Count(),
                Overdue = g.Count(t => t.Status != TaskItemStatus.Done && t.DueDate < today)
            })
            .ToListAsync(ct);
        int CountOf(TaskItemStatus status) => counts.SingleOrDefault(c => c.Status == status)?.Count ?? 0;

        var role = tenant.RequireRole();
        var isLead = project.OwnerId == currentUser.Id;
        return new ProjectDto(
            project.Id, project.Name, project.Description, project.CustomerId, project.Customer?.CompanyName,
            new PersonDto(project.OwnerId, project.Owner.User.FullName),
            project.Team.Select(m => new PersonDto(m.UserId, m.Member.User.FullName))
                .OrderBy(m => m.FullName, StringComparer.OrdinalIgnoreCase).ToList(),
            project.StartDate, project.DueDate, project.Priority, project.Status, project.CreatedAt,
            new TaskStats(counts.Sum(c => c.Count), CountOf(TaskItemStatus.ToDo), CountOf(TaskItemStatus.InProgress),
                CountOf(TaskItemStatus.Review), CountOf(TaskItemStatus.Done), counts.Sum(c => c.Overdue)),
            new ProjectPermissions(
                ProjectPolicy.CanAdminister(role),
                ProjectPolicy.CanManage(role, isLead),
                ProjectPolicy.CanContribute(role, project.Team.Any(m => m.UserId == currentUser.Id))));
    }

    public async Task<Guid> CreateAsync(SaveProjectRequest request, CancellationToken ct)
    {
        await RequireFreeNameAsync(request.Name, null, ct);
        await RequireCurrentCustomerAsync(request.CustomerId, ct);
        var team = await ResolveTeamAsync(request, ct);

        var now = clock.GetUtcNow();
        var workspaceId = tenant.RequireWorkspaceId();
        var project = new Project(workspaceId, request.Name, request.LeadId!.Value, request.CustomerId,
            request.StartDate, request.DueDate, request.Priority!.Value, now);
        project.Update(ToDetails(request), now);
        db.Projects.Add(project);
        db.ProjectMembers.AddRange(team.Select(userId => new ProjectMember(workspaceId, project.Id, userId, now)));
        Record("project.created", project);
        await db.SaveChangesAsync(ct);
        return project.Id;
    }

    public async Task UpdateAsync(Guid id, SaveProjectRequest request, CancellationToken ct)
    {
        var project = await db.Projects.SingleOrDefaultAsync(p => p.Id == id, ct) ?? throw NotFound();
        var role = tenant.RequireRole();
        if (!ProjectPolicy.CanManage(role, project.OwnerId == currentUser.Id))
            throw new ForbiddenException("forbidden", "Your role does not allow this.");
        if (request.LeadId != project.OwnerId && !ProjectPolicy.CanAdminister(role))
            throw new ForbiddenException("forbidden", "Only an admin or the owner can change the project lead.");

        await RequireFreeNameAsync(request.Name, id, ct);
        if (request.CustomerId != project.CustomerId)
            await RequireCurrentCustomerAsync(request.CustomerId, ct);
        var team = await ResolveTeamAsync(request, ct);

        var now = clock.GetUtcNow();
        var before = (project.Name, project.Status, project.Priority, project.StartDate, project.DueDate,
            project.OwnerId, project.CustomerId, project.Description);
        project.Update(ToDetails(request), now);

        var members = await db.ProjectMembers.Where(m => m.ProjectId == id).ToListAsync(ct);
        var removed = members.Where(m => !team.Contains(m.UserId)).ToList();
        db.ProjectMembers.RemoveRange(removed);
        db.ProjectMembers.AddRange(team.Except(members.Select(m => m.UserId))
            .Select(userId => new ProjectMember(project.WorkspaceId, id, userId, now)));

        // Open work must not stay with someone who left the team; finished work keeps its author.
        var removedIds = removed.ConvertAll(m => (Guid?)m.UserId);
        if (removedIds.Count > 0)
        {
            var orphaned = await db.Tasks.Where(t => t.ProjectId == id && t.Status != TaskItemStatus.Done
                                                     && removedIds.Contains(t.AssigneeId)).ToListAsync(ct);
            orphaned.ForEach(t => t.Unassign(now));
        }

        var people = before.OwnerId == project.OwnerId ? [] : await db.Users
            .Where(u => u.Id == before.OwnerId || u.Id == project.OwnerId).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        var changes = new ChangeSet()
            .Add("Name", before.Name, project.Name)
            .Add("Status", before.Status, project.Status)
            .Add("Priority", before.Priority, project.Priority)
            .Add("StartDate", before.StartDate, project.StartDate)
            .Add("DueDate", before.DueDate, project.DueDate)
            .Add("Lead", people.GetValueOrDefault(before.OwnerId), people.GetValueOrDefault(project.OwnerId))
            .AddHidden("Customer", before.CustomerId, project.CustomerId)
            .AddHidden("Description", before.Description, project.Description)
            .AddHidden("Team", "", string.Join(',', members.Select(m => m.UserId).ToHashSet().SetEquals(team) ? [] : team));
        if (!changes.IsEmpty)
            Record(before.Status == project.Status ? "project.updated" : "project.status_changed", project, changes);

        await db.SaveChangesAsync(ct);
    }

    /// <summary>Only for projects that never had a task; anything else is cancelled or completed instead.</summary>
    public Task DeleteAsync(Guid id, CancellationToken ct) => db.InTransactionAsync(async () =>
    {
        // The lock keeps a task from being added between the check and the delete.
        await db.LockProjectAsync(id, ct);
        var project = await db.Projects.SingleOrDefaultAsync(p => p.Id == id, ct) ?? throw NotFound();
        if (await db.Tasks.AnyAsync(t => t.ProjectId == id, ct))
            throw new ConflictException("project_has_tasks", "This project has tasks. Set its status to cancelled instead.");
        db.Projects.Remove(project);
        Record("project.deleted", project);
        await db.SaveChangesAsync(ct);
    }, ct);

    /// <summary>
    /// Dates have no time zone, so around midnight the client's date can differ from UTC. It is
    /// accepted only within that one day, which leaves nothing to gain from lying about it.
    /// </summary>
    internal static DateOnly ResolveToday(DateOnly? claimed, TimeProvider clock)
    {
        var utc = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        return claimed is { } date && Math.Abs(date.DayNumber - utc.DayNumber) <= 1 ? date : utc;
    }

    private void Record(string action, Project project, ChangeSet? changes = null)
    {
        activity.Record(action, AuditSubject.Project, project.Id, project.Name, changes, project.Id);
        activity.Publish(RealtimeKind.Project, project.Id);
    }

    internal static NotFoundException NotFound() => new("project_not_found", "This project does not exist.");

    private async Task RequireFreeNameAsync(string name, Guid? exceptId, CancellationToken ct)
    {
        var trimmed = name.Trim();
        if (await db.Projects.AnyAsync(p => p.Name == trimmed && p.Id != exceptId, ct))
            throw FieldError.For(nameof(SaveProjectRequest.Name), "This name is already in use.");
    }

    private async Task RequireCurrentCustomerAsync(Guid? customerId, CancellationToken ct)
    {
        if (customerId is not null && !await db.Customers.AnyAsync(c => c.Id == customerId && c.ArchivedAt == null, ct))
            throw FieldError.For(nameof(SaveProjectRequest.CustomerId), "Choose a current customer of this workspace.");
    }

    private async Task<HashSet<Guid>> ResolveTeamAsync(SaveProjectRequest request, CancellationToken ct)
    {
        var leadId = request.LeadId!.Value;
        HashSet<Guid> team = [.. request.MemberIds ?? [], leadId];
        var known = await db.WorkspaceMembers.Where(m => team.Contains(m.UserId)).Select(m => m.UserId).ToListAsync(ct);
        if (!known.Contains(leadId))
            throw FieldError.For(nameof(SaveProjectRequest.LeadId), "Choose a member of this workspace.");
        if (known.Count != team.Count)
            throw FieldError.For(nameof(SaveProjectRequest.MemberIds), "Everyone on the team must be a member of this workspace.");
        return team;
    }

    private static ProjectDetails ToDetails(SaveProjectRequest r) => new(
        r.Name, r.Description, r.CustomerId, r.LeadId!.Value, r.StartDate, r.DueDate, r.Priority!.Value, r.Status!.Value);
}
