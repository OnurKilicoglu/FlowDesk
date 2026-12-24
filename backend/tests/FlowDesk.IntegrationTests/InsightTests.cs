using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using FlowDesk.Application.Activity;
using FlowDesk.Application.Common;
using FlowDesk.Application.Dashboard;
using FlowDesk.Application.Notifications;
using FlowDesk.Application.Tasks;
using FlowDesk.Domain.Auditing;
using FlowDesk.Domain.Common;
using FlowDesk.Domain.Notifications;
using FlowDesk.Domain.Projects;
using FlowDesk.Domain.Tasks;
using FlowDesk.Infrastructure.Notifications;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FlowDesk.IntegrationTests;

public sealed class DashboardTests(ApiFixture api) : WorkTestBase(api)
{
    private static Task<DashboardDto> DashboardAsync(Account who, Team team, int days = 30, string zone = "UTC") =>
        GetAsync<DashboardDto>(who, $"{team.Url}/dashboard?days={days}&timeZone={Uri.EscapeDataString(zone)}");

    private async Task CompletedAtAsync(Team team, TaskDto task, DateTimeOffset at)
    {
        await using var db = Api.NewDbContext(team.Id);
        await db.Tasks.Where(t => t.Id == task.Id).ExecuteUpdateAsync(s => s.SetProperty(t => t.CompletedAt, at), Ct);
    }

    [Fact]
    public async Task Figures_match_the_data_and_follow_the_documented_rules()
    {
        var team = await NewTeamAsync();
        var customer = await NewCustomerAsync(team, "Kept");
        var hidden = await NewCustomerAsync(team, "Archived");
        await team.Owner.Http.PostAsync($"{team.Url}/customers/{hidden.Id}/archive", null, Ct);

        async Task<Guid> Project(string name, string status, DateOnly? due = null) =>
            (await ReadAsync<Application.Projects.ProjectDto>(await team.Owner.Http.PostAsJsonAsync($"{team.Url}/projects",
                ProjectBody(name, team.Owner, [team.Member], customer.Id, status, due: due), Ct), HttpStatusCode.Created)).Id;
        var active = await Project("Active", "Active");
        var late = await Project("Late", "Active", Today.AddDays(-1));
        await Project("Finished", "Completed");
        var cancelled = await Project("Cancelled", "Cancelled");

        await NewTaskAsync(team, active, "overdue", team.Member, due: Today.AddDays(-1));
        await NewTaskAsync(team, active, "today", team.Member, "InProgress", Today);
        await NewTaskAsync(team, active, "far away", due: Today.AddDays(15));
        await NewTaskAsync(team, late, "done today", team.Member, "Done", Today.AddDays(-9));
        await CompletedAtAsync(team, await NewTaskAsync(team, active, "done before", status: "Done"), DateTimeOffset.UtcNow.AddDays(-8));
        await CompletedAtAsync(team, await NewTaskAsync(team, active, "done long ago", status: "Done"), DateTimeOffset.UtcNow.AddDays(-20));
        await NewTaskAsync(team, cancelled, "of a cancelled project", team.Member, due: Today.AddDays(-3));
        var archived = await NewTaskAsync(team, active, "archived", team.Member, due: Today.AddDays(-3));
        await team.Owner.Http.PostAsync($"{team.Url}/tasks/{archived.Id}/archive", null, Ct);

        var week = await DashboardAsync(team.Member, team, 7);
        Assert.Equal((1, 2, 1, 33), (week.Customers, week.ActiveProjects, week.CompletedProjects, week.ProjectCompletionRate));
        Assert.Equal((6, 3, 1), (week.Tasks, week.DoneTasks, week.OverdueTasks));
        Assert.Equal((1, 1, 6), (week.CompletedInPeriod, week.CompletedInPreviousPeriod, week.CreatedInPeriod));
        Assert.Equal(7, week.Completions.Count);
        Assert.Equal(new DailyCount(Today, 1), week.Completions[^1]);
        Assert.Equal([0, 2, 0, 1, 1], week.ProjectsByStatus.Select(s => s.Count));
        Assert.Equal(new PriorityCount(Priority.High, 3), week.OpenTasksByPriority.Single(p => p.Count > 0));

        var member = week.Workload.Single(w => w.Person?.Id == team.Member.Id);
        Assert.Equal((2, 1), (member.Open, member.Overdue));
        Assert.Equal(new WorkloadDto(null, 1, 0), week.Workload[^1]);
        Assert.Equal(4, week.Workload.Count); // Three members, including idle ones, and "unassigned".
        Assert.Equal("today", Assert.Single(week.Deadlines).Title);
        Assert.Equal(["Late", "Active"], week.Attention.Select(p => p.Name));
        Assert.Equal((true, 0, 100), (week.Attention[0].IsLate, week.Attention[0].OverdueTasks, week.Attention[0].Progress));

        var month = await DashboardAsync(team.Member, team);
        Assert.Equal((3, 0, 30), (month.CompletedInPeriod, month.CompletedInPreviousPeriod, month.Completions.Count));
        Assert.Equal(month.CompletedInPeriod, month.Completions.Sum(c => c.Count));
    }

    [Fact]
    public async Task Days_begin_at_the_callers_midnight()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team);
        // 22:30 UTC two days ago is already the next day in Istanbul (UTC+3) and still the same day in New York.
        var instant = new DateTimeOffset(Today.AddDays(-2).ToDateTime(new TimeOnly(22, 30)), TimeSpan.Zero);
        await CompletedAtAsync(team, await NewTaskAsync(team, project.Id, "late evening", status: "Done"), instant);

        async Task<DateOnly> Day(string zone) =>
            (await DashboardAsync(team.Owner, team, 7, zone)).Completions.Single(c => c.Count == 1).Day;
        Assert.Equal(Today.AddDays(-2), await Day("UTC"));
        Assert.Equal(Today.AddDays(-1), await Day("Europe/Istanbul"));
        Assert.Equal(Today.AddDays(-2), await Day("America/New_York"));

        foreach (var query in new[] { "days=14", "timeZone=Mars/Olympus", "timeZone=" + new string('A', 65) })
            await AssertProblemAsync(await team.Owner.Http.GetAsync($"{team.Url}/dashboard?{query}", Ct),
                HttpStatusCode.BadRequest, "validation_failed");
    }

    [Fact]
    public async Task Tenants_never_share_figures()
    {
        var (a, b) = (await NewTeamAsync(), await NewTeamAsync());
        await NewCustomerAsync(b);
        await NewTaskAsync(b, (await NewProjectAsync(b)).Id, "Secret plan", due: Today);
        Assert.Equal(1, (await DashboardAsync(b.Member, b)).Tasks); // Also fills the cache for B.

        var own = await DashboardAsync(a.Owner, a);
        Assert.Equal((0, 0, 0, 0), (own.Customers, own.ActiveProjects, own.Tasks, own.Deadlines.Count));
        foreach (var path in new[] { "dashboard", "activity" })
            await AssertProblemAsync(
                await a.Owner.Http.GetAsync($"{b.Url}/{path}", Ct), HttpStatusCode.NotFound, "workspace_not_found");
    }

    [Fact]
    public async Task Cached_figures_are_replaced_as_soon_as_something_changes()
    {
        var team = await NewTeamAsync();
        var customer = await NewCustomerAsync(team, "One");
        Assert.Equal(1, (await DashboardAsync(team.Owner, team)).Customers);

        // A change behind the application's back stays unnoticed, which proves the cache is in use.
        await using (var db = Api.NewDbContext(team.Id))
            await db.Customers.Where(c => c.Id == customer.Id).ExecuteDeleteAsync(Ct);
        Assert.Equal(1, (await DashboardAsync(team.Member, team)).Customers);

        await NewCustomerAsync(team, "Two");
        await NewCustomerAsync(team, "Three");
        Assert.Equal(2, (await DashboardAsync(team.Member, team)).Customers);
    }

    [Fact]
    public async Task Without_redis_figures_are_computed_and_always_current()
    {
        var team = await NewTeamAsync();
        await using var degraded = Api.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Redis", "127.0.0.1:1"));
        // The same signing key is used, so the owner's token is valid here too.
        var http = degraded.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        http.DefaultRequestHeaders.Authorization = team.Owner.Http.DefaultRequestHeaders.Authorization;
        var owner = team.Owner with { Http = http };

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(i, (await DashboardAsync(owner, team)).Customers);
            Assert.Equal(HttpStatusCode.Created,
                (await http.PostAsJsonAsync($"{team.Url}/customers", CustomerBody($"C{i}"), Ct)).StatusCode);
        }
    }

    /// <summary>
    /// Not part of a normal run. Prints timings for docs/architecture.md:
    /// <c>dotnet test --project tests/FlowDesk.IntegrationTests -c Release -- -explicit only</c>
    /// </summary>
    [Fact(Explicit = true)]
    public async Task Measure_with_50000_tasks()
    {
        var team = await NewTeamAsync();
        await using (var db = Api.NewDbContext(team.Id))
        {
            db.Database.SetCommandTimeout(120);
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO projects (id, workspace_id, name, owner_id, status, priority, created_at, updated_at)
                SELECT gen_random_uuid(), {team.Id}, 'P' || i, {team.Owner.Id},
                       (ARRAY['Planned','Active','Active','OnHold','Completed','Cancelled'])[1 + i % 6], 'Medium', now(), now()
                FROM generate_series(1, 200) i
                """, Ct);
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO tasks (id, workspace_id, project_id, title, status, priority, position, assignee_id, created_by_id,
                                   due_date, completed_at, created_at, updated_at, labels)
                SELECT gen_random_uuid(), {team.Id}, p.id, 'Task ' || i, s.status,
                       (ARRAY['Low','Medium','High','Urgent'])[1 + i % 4], i * 1024,
                       (ARRAY[{team.Owner.Id}, {team.Admin.Id}, {team.Member.Id}, NULL]::uuid[])[1 + i % 4], {team.Owner.Id},
                       current_date + (i % 60) - 30,
                       CASE WHEN s.status = 'Done' THEN now() - (i % 200) * interval '1 day' END,
                       now() - (i % 200) * interval '1 day', now(), ARRAY[]::text[]
                FROM (SELECT id, row_number() OVER () AS n FROM projects WHERE workspace_id = {team.Id}) p
                JOIN generate_series(1, 50000) i ON i % 200 = p.n - 1
                CROSS JOIN LATERAL (SELECT (ARRAY['ToDo','InProgress','Review','Done','Done'])[1 + i % 5] AS status) s
                """, Ct);
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO audit_logs (id, workspace_id, actor_id, action, entity_type, entity_id, name, changes, occurred_at)
                SELECT gen_random_uuid(), {team.Id}, {team.Owner.Id}, 'task.created', 'Task', gen_random_uuid(), 'Task ' || i, '[]',
                       now() - i * interval '1 minute'
                FROM generate_series(1, 100000) i
                """, Ct);
            await db.Database.ExecuteSqlRawAsync("ANALYZE tasks, projects, audit_logs", Ct);
        }

        var cache = Api.Services.GetRequiredService<IWorkspaceCache>();
        async Task Measure(string name, string url, bool cold)
        {
            var times = new List<double>();
            for (var i = 0; i < 25; i++)
            {
                if (cold)
                    await cache.InvalidateAsync(team.Id);
                var watch = Stopwatch.StartNew();
                (await team.Owner.Http.GetAsync(url, Ct)).EnsureSuccessStatusCode();
                if (i >= 5) // The first rounds warm up the runtime and the database.
                    times.Add(watch.Elapsed.TotalMilliseconds);
            }

            times.Sort();
            TestContext.Current.TestOutputHelper!.WriteLine($"{name}: median {times[10]:F0} ms, slowest {times[^1]:F0} ms");
        }

        var project = await NewProjectAsync(team);
        await using (var db = Api.NewDbContext(team.Id))
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO tasks (id, workspace_id, project_id, title, status, priority, position, created_by_id, created_at, updated_at, labels)
                SELECT gen_random_uuid(), {team.Id}, {project.Id}, 'Card ' || i, (ARRAY['ToDo','InProgress','Review','Done'])[1 + i % 4],
                       'Medium', i * 1024, {team.Owner.Id}, now(), now(), ARRAY[]::text[]
                FROM generate_series(1, 500) i
                """, Ct);
        }

        await Measure("Board with 500 cards", $"{team.Url}/projects/{project.Id}/tasks", false);
        await Measure("Dashboard, computed", $"{team.Url}/dashboard?days=90&timeZone=Europe/Istanbul", true);
        await Measure("Dashboard, cached", $"{team.Url}/dashboard?days=90&timeZone=Europe/Istanbul", false);
        await Measure("Activity, first page", $"{team.Url}/activity", false);
        await Measure("Activity, search", $"{team.Url}/activity?search=4999", false);
        await Measure("Project list with progress", $"{team.Url}/projects?pageSize=18", false);
    }
}

public sealed class AuditTests(ApiFixture api) : WorkTestBase(api)
{
    private static async Task<IReadOnlyList<ActivityDto>> HistoryAsync(Account who, Team team, string query = "") =>
        (await GetAsync<PagedResult<ActivityDto>>(who, $"{team.Url}/activity?pageSize=100&{query}")).Items;

    [Fact]
    public async Task Work_is_recorded_with_who_what_and_how()
    {
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);
        var team = await NewTeamAsync();
        var customer = await NewCustomerAsync(team, "Northwind");
        await team.Admin.Http.PutAsJsonAsync($"{team.Url}/customers/{customer.Id}", new
        {
            companyName = "Northwind",
            status = "Inactive",
            email = "private@example.test",
            phone = "+90 555 000",
            notes = "Confidential"
        }, Ct);
        var project = await NewProjectAsync(team, team.Owner, team.Member);
        await team.Owner.Http.PutAsJsonAsync($"{team.Url}/projects/{project.Id}",
            ProjectBody("Renamed", team.Owner, [team.Member], status: "OnHold"), Ct);
        var task = await NewTaskAsync(team, project.Id, "Draft");
        await team.Owner.Http.PutAsJsonAsync($"{team.Url}/tasks/{task.Id}",
            new { title = "Draft", priority = "High", assigneeId = team.Member.Id, labels = new[] { "api" }, version = task.Version }, Ct);
        task = (await GetAsync<TaskDetailDto>(team.Member, $"{team.Url}/tasks/{task.Id}")).Task;
        await ReadAsync<TaskDto>(await MoveAsync(team.Member, team, task, "Review"));
        await team.Member.Http.PostAsJsonAsync($"{team.Url}/tasks/{task.Id}/comments", new { body = "Top secret remark" }, Ct);

        var history = await HistoryAsync(team.Owner, team);
        Assert.Equal(
            ["task.commented", "task.status_changed", "task.assigned", "task.created", "project.status_changed",
                "project.created", "customer.updated", "customer.created"],
            history.Where(a => a.EntityType is AuditSubject.Customer or AuditSubject.Project or AuditSubject.Task).Select(a => a.Action));
        Assert.All(history, a => Assert.InRange(a.OccurredAt, before, DateTimeOffset.UtcNow.AddSeconds(1)));
        Assert.All(history, a => Assert.Equal(TimeSpan.Zero, a.OccurredAt.Offset));

        var moved = history.Single(a => a.Action == "task.status_changed");
        Assert.Equal((team.Member.Id, task.Id, "Draft", project.Id), (moved.Actor.Id, moved.EntityId, moved.Name, moved.ProjectId));
        Assert.Equal(new FieldChange("Status", "ToDo", "Review"), Assert.Single(moved.Changes));
        Assert.Equal(new FieldChange("Assignee", null, "Test User"), Assert.Single(history.Single(a => a.Action == "task.assigned").Changes));
        Assert.Contains(new FieldChange("Status", "Active", "OnHold"), history.Single(a => a.Action == "project.status_changed").Changes);

        // Personal data and free text are named, never quoted.
        Assert.Contains(new FieldChange("Email"), history.Single(a => a.Action == "customer.updated").Changes);
        var raw = await team.Owner.Http.GetStringAsync($"{team.Url}/activity?pageSize=100", Ct);
        foreach (var secret in new[] { "private@", "+90 555", "Confidential", "Top secret", ApiFixture.Password, team.Member.Email })
            Assert.DoesNotContain(secret, raw);
    }

    [Fact]
    public async Task Membership_changes_are_recorded_for_admins_only()
    {
        var team = await NewTeamAsync();
        await SetRoleAsync(team.Owner, team, team.Member, "Admin");
        await SetRoleAsync(team.Owner, team, team.Member, "Member");
        await NewCustomerAsync(team);

        var all = await HistoryAsync(team.Admin, team);
        Assert.Equal(new FieldChange("Role", "Member", "Admin"), Assert.Single(all.Last(a => a.Action == "member.role_changed").Changes));
        Assert.Equal(2, all.Count(a => a.Action == "member.joined"));
        Assert.Equal(2, all.Count(a => a.Action == "invitation.created"));
        Assert.Single(all, a => a.Action == "workspace.created");

        Assert.Equal("customer.created", Assert.Single(await HistoryAsync(team.Member, team)).Action);
        Assert.Empty(await HistoryAsync(team.Member, team, "entityType=Member"));

        await RemoveAsync(team.Owner, team, team.Member);
        Assert.Equal(team.Member.Id, (await HistoryAsync(team.Owner, team)).First(a => a.Action == "member.removed").EntityId);
    }

    [Fact]
    public async Task History_can_be_filtered_and_searched()
    {
        var team = await NewTeamAsync();
        var first = await NewCustomerAsync(team, "Işık");
        await NewCustomerAsync(team, "Other");
        await NewProjectAsync(team);

        Assert.Equal(first.Id, Assert.Single(await HistoryAsync(team.Owner, team, "search=ISIK")).EntityId);
        Assert.Equal(2, (await HistoryAsync(team.Owner, team, "entityType=Customer")).Count);
        Assert.Single(await HistoryAsync(team.Owner, team, $"entityId={first.Id}"));
        Assert.All(await HistoryAsync(team.Owner, team, $"actorId={team.Admin.Id}"), a => Assert.Equal(team.Admin.Id, a.Actor.Id));
        var tomorrow = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(1).ToString("O"));
        Assert.Empty(await HistoryAsync(team.Owner, team, $"from={tomorrow}"));
        Assert.NotEmpty(await HistoryAsync(team.Owner, team, $"to={tomorrow}"));
        Assert.Single((await GetAsync<PagedResult<ActivityDto>>(team.Owner, $"{team.Url}/activity?pageSize=1")).Items);
    }

    [Fact]
    public async Task Neither_the_application_nor_sql_can_alter_history()
    {
        var team = await NewTeamAsync();
        await using var db = Api.NewDbContext(team.Id);

        await Assert.ThrowsAnyAsync<Exception>(() => db.AuditLogs.ExecuteDeleteAsync(Ct));
        await Assert.ThrowsAnyAsync<Exception>(
            () => db.AuditLogs.ExecuteUpdateAsync(s => s.SetProperty(a => a.Action, "forged"), Ct));
        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync("TRUNCATE audit_logs", Ct));
        db.Remove(await db.AuditLogs.FirstAsync(Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Ct));

        // No endpoint offers it either.
        var id = (await HistoryAsync(team.Owner, team))[0].Id;
        foreach (var method in new[] { HttpMethod.Delete, HttpMethod.Put, HttpMethod.Post })
        {
            Assert.Equal(HttpStatusCode.MethodNotAllowed,
                (await team.Owner.Http.SendAsync(new HttpRequestMessage(method, $"{team.Url}/activity"), Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await team.Owner.Http.SendAsync(new HttpRequestMessage(method, $"{team.Url}/activity/{id}"), Ct)).StatusCode);
        }
    }

    [Fact]
    public async Task Refused_and_empty_changes_leave_no_trace()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Owner, team.Member);
        var task = await NewTaskAsync(team, project.Id, "Draft", team.Member);
        var before = (await HistoryAsync(team.Owner, team)).Count;

        await MoveAsync(team.Owner, team, task, "Done", version: task.Version + 1);
        await SetRoleAsync(team.Owner, team, team.Member, "Member");
        await MoveAsync(team.Owner, team, task, "ToDo"); // Same column: an order, not an event.
        await team.Member.Http.DeleteAsync($"{team.Url}/projects/{project.Id}", Ct);

        Assert.Equal(before, (await HistoryAsync(team.Owner, team)).Count);
    }
}

public sealed class NotificationTests(ApiFixture api) : WorkTestBase(api)
{
    private const string Url = "/api/me/notifications";

    private static async Task<IReadOnlyList<NotificationDto>> InboxAsync(Account who, bool unread = false) =>
        (await GetAsync<PagedResult<NotificationDto>>(who, $"{Url}?unread={unread}")).Items
        .Where(n => n.Type != NotificationType.WorkspaceInvited).ToList();

    [Fact]
    public async Task People_hear_about_their_tasks_but_not_about_their_own_actions()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Owner, team.Member, team.Admin);
        var task = await NewTaskAsync(team, project.Id, "Draft", team.Member);
        await NewTaskAsync(team, project.Id, "Own", team.Owner);

        var assigned = Assert.Single(await InboxAsync(team.Member));
        Assert.Equal((NotificationType.TaskAssigned, "Draft", "Test User", project.Id, task.Id, "Acme"),
            (assigned.Type, assigned.Subject, assigned.ActorName, assigned.ProjectId, assigned.TaskId, assigned.WorkspaceName));
        Assert.Empty(await InboxAsync(team.Owner));

        await ReadAsync<TaskDto>(await MoveAsync(team.Member, team, task, "Review"));
        await team.Admin.Http.PostAsJsonAsync($"{team.Url}/tasks/{task.Id}/comments", new { body = "Hello" }, Ct);

        // The creator learns of both, the assignee only of the comment, the commenter of nothing.
        Assert.Equal([NotificationType.TaskCommented, NotificationType.TaskStatusChanged], (await InboxAsync(team.Owner)).Select(n => n.Type));
        Assert.Equal("Review", (await InboxAsync(team.Owner))[1].Detail);
        Assert.Equal([NotificationType.TaskCommented, NotificationType.TaskAssigned], (await InboxAsync(team.Member)).Select(n => n.Type));
        Assert.Empty(await InboxAsync(team.Admin));
    }

    [Fact]
    public async Task Repeated_events_are_merged_until_they_are_read()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Owner, team.Member);
        var task = await NewTaskAsync(team, project.Id, "Busy", team.Member);
        Task Comment() => team.Owner.Http.PostAsJsonAsync($"{team.Url}/tasks/{task.Id}/comments", new { body = "Hi" }, Ct);

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Comment()));
        var merged = (await InboxAsync(team.Member)).Single(n => n.Type == NotificationType.TaskCommented);
        Assert.Equal(5, merged.Occurrences);

        await team.Member.Http.PostAsync($"{Url}/{merged.Id}/read", null, Ct);
        await Comment();
        Assert.Equal([1, 5], (await InboxAsync(team.Member)).Where(n => n.Type == NotificationType.TaskCommented).Select(n => n.Occurrences));
    }

    [Fact]
    public async Task Notifications_and_their_read_state_survive_signing_in_again()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Owner, team.Member);
        foreach (var title in new[] { "one", "two", "three" })
            await NewTaskAsync(team, project.Id, title, team.Member);
        var one = (await InboxAsync(team.Member)).Single(n => n.Subject == "one");

        Assert.Equal(HttpStatusCode.NoContent, (await team.Member.Http.PostAsync($"{Url}/{one.Id}/read", null, Ct)).StatusCode);

        var http = Api.NewClient();
        var login = await http.PostAsJsonAsync("/api/auth/login", new { email = team.Member.Email, password = ApiFixture.Password }, Ct);
        http.DefaultRequestHeaders.Authorization = new("Bearer", (await ReadAsync<API.Auth.AuthResponse>(login)).AccessToken);
        var again = team.Member with { Http = http };
        Assert.Equal(["three", "two"], (await InboxAsync(again, unread: true)).Select(n => n.Subject));
        Assert.NotNull((await InboxAsync(again)).Single(n => n.Id == one.Id).ReadAt);
        // The invitation that brought them here is unread as well.
        Assert.Equal(3, (await GetAsync<UnreadCountDto>(again, $"{Url}/unread-count")).Count);

        await http.PostAsync($"{Url}/read-all", null, Ct);
        Assert.Equal(0, (await GetAsync<UnreadCountDto>(again, $"{Url}/unread-count")).Count);
    }

    [Fact]
    public async Task Nobody_can_read_or_mark_someone_elses_notifications()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Owner, team.Member);
        await NewTaskAsync(team, project.Id, "Private", team.Member);
        var id = Assert.Single(await InboxAsync(team.Member)).Id;

        await AssertProblemAsync(await team.Owner.Http.PostAsync($"{Url}/{id}/read", null, Ct),
            HttpStatusCode.NotFound, "notification_not_found");
        await team.Owner.Http.PostAsync($"{Url}/read-all", null, Ct);
        Assert.Null(Assert.Single(await InboxAsync(team.Member)).ReadAt);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Api.NewClient().GetAsync(Url, Ct)).StatusCode);
    }

    [Fact]
    public async Task Leaving_a_workspace_takes_its_notifications_away_and_keeps_the_others()
    {
        var (a, b) = (await NewTeamAsync(), await NewTeamAsync());
        await JoinAsync(b.Owner, b.Id, a.Member, "Member");
        await NewTaskAsync(a, (await NewProjectAsync(a, a.Owner, a.Member)).Id, "In A", a.Member);
        await NewTaskAsync(b, (await NewProjectAsync(b, b.Owner, a.Member)).Id, "In B", a.Member);
        Assert.Equal(["In B", "In A"], (await InboxAsync(a.Member)).Select(n => n.Subject));

        await RemoveAsync(b.Owner, b, a.Member);

        Assert.Equal("In A", Assert.Single(await InboxAsync(a.Member)).Subject);
        Assert.Empty(await InboxAsync(b.Member));
    }

    [Fact]
    public async Task An_invitation_is_announced_to_existing_users_without_revealing_the_link()
    {
        var (owner, guest) = (await NewAccountAsync(), await NewAccountAsync());
        var workspace = await CreateWorkspaceAsync(owner, "Studio");
        var created = await InviteAsync(owner, workspace.Id, guest.Email);
        await InviteAsync(owner, workspace.Id, ApiFixture.NewEmail()); // Nobody to tell.

        var raw = await guest.Http.GetStringAsync(Url, Ct);
        var item = Assert.Single((await GetAsync<PagedResult<NotificationDto>>(guest, Url)).Items);
        Assert.Equal((NotificationType.WorkspaceInvited, "Studio", "Member"), (item.Type, item.Subject, item.Detail));
        Assert.DoesNotContain(created.Token, raw);
    }

    [Fact]
    public async Task Due_tasks_are_announced_once_per_date()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Owner, team.Member);
        var soon = await NewTaskAsync(team, project.Id, "tomorrow", team.Member, due: Today.AddDays(1));
        await NewTaskAsync(team, project.Id, "later", team.Member, due: Today.AddDays(4));
        await NewTaskAsync(team, project.Id, "done", team.Member, "Done", Today);
        await team.Member.Http.PostAsync($"{Url}/read-all", null, Ct);

        async Task ScanAsync()
        {
            await using var scope = Api.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<DueSoonScanner>().RunAsync(Ct);
        }

        await Task.WhenAll(ScanAsync(), ScanAsync(), ScanAsync());
        var reminder = Assert.Single(await InboxAsync(team.Member, unread: true));
        Assert.Equal((NotificationType.TaskDueSoon, "tomorrow", $"{Today.AddDays(1):yyyy-MM-dd}"),
            (reminder.Type, reminder.Subject, reminder.Detail));

        // Reading it does not bring it back, but a new date is news.
        await team.Member.Http.PostAsync($"{Url}/read-all", null, Ct);
        await ScanAsync();
        Assert.Empty(await InboxAsync(team.Member, unread: true));
        await using (var db = Api.NewDbContext(team.Id))
            await db.Tasks.Where(t => t.Id == soon.Id).ExecuteUpdateAsync(s => s.SetProperty(t => t.DueDate, Today), Ct);
        await ScanAsync();
        Assert.Single(await InboxAsync(team.Member, unread: true));
    }
}
