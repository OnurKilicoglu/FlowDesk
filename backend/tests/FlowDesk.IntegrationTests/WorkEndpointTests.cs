using System.Net;
using System.Net.Http.Json;
using FlowDesk.Application.Common;
using FlowDesk.Application.Customers;
using FlowDesk.Application.Projects;
using FlowDesk.Application.Tasks;
using FlowDesk.Domain.Customers;
using FlowDesk.Domain.Tasks;
using FlowDesk.Infrastructure.Auth;
using FlowDesk.Infrastructure.Demo;
using FlowDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FlowDesk.IntegrationTests;

public abstract class WorkTestBase(ApiFixture api) : WorkspaceTestBase(api)
{
    protected static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    protected static async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        if (response.StatusCode != expected)
            Assert.Fail($"{response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
        return (await response.Content.ReadFromJsonAsync<T>(Json, Ct))!;
    }

    protected static async Task<T> GetAsync<T>(Account who, string url) => await ReadAsync<T>(await who.Http.GetAsync(url, Ct));

    protected static object CustomerBody(string name, string status = "Active", string? contact = null, string? industry = null) =>
        new { companyName = name, status, contactName = contact, industry, email = "info@example.test", notes = "Note" };

    protected static async Task<CustomerDto> NewCustomerAsync(Team team, string name = "Northwind") =>
        await ReadAsync<CustomerDto>(await team.Owner.Http.PostAsJsonAsync($"{team.Url}/customers", CustomerBody(name), Ct),
            HttpStatusCode.Created);

    protected static object ProjectBody(string name, Account lead, Account[]? members = null, Guid? customerId = null,
        string status = "Active", string priority = "Medium", DateOnly? start = null, DateOnly? due = null) => new
        {
            name,
            leadId = lead.Id,
            memberIds = members?.Select(m => m.Id),
            customerId,
            status,
            priority,
            startDate = start,
            dueDate = due
        };

    protected static async Task<ProjectDto> NewProjectAsync(Team team, Account? lead = null, params Account[] members) =>
        await ReadAsync<ProjectDto>(await team.Owner.Http.PostAsJsonAsync($"{team.Url}/projects",
            ProjectBody($"Project {Guid.NewGuid():N}", lead ?? team.Owner, members), Ct), HttpStatusCode.Created);

    protected static Task<HttpResponseMessage> CreateTaskRawAsync(
        Account who, Team team, Guid projectId, string title, Account? assignee = null, string status = "ToDo", DateOnly? due = null) =>
        who.Http.PostAsJsonAsync($"{team.Url}/projects/{projectId}/tasks",
            new { title, priority = "High", assigneeId = assignee?.Id, status, dueDate = due, labels = new[] { "api" } }, Ct);

    protected static async Task<TaskDto> NewTaskAsync(
        Team team, Guid projectId, string title, Account? assignee = null, string status = "ToDo", DateOnly? due = null) =>
        await ReadAsync<TaskDto>(await CreateTaskRawAsync(team.Owner, team, projectId, title, assignee, status, due),
            HttpStatusCode.Created);

    protected static Task<HttpResponseMessage> MoveAsync(
        Account who, Team team, TaskDto task, string status, Guid? after = null, uint? version = null) =>
        who.Http.PostAsJsonAsync($"{team.Url}/tasks/{task.Id}/move",
            new { status, afterTaskId = after, version = version ?? task.Version }, Ct);

    protected static async Task<string> ColumnAsync(Team team, Guid projectId, TaskItemStatus status) =>
        string.Join(' ', (await GetAsync<List<TaskDto>>(team.Owner, $"{team.Url}/projects/{projectId}/tasks"))
            .Where(t => t.Status == status).Select(t => t.Title));
}

public sealed class CustomerEndpointTests(ApiFixture api) : WorkTestBase(api)
{
    [Fact]
    public async Task Customers_can_be_created_read_updated_and_deleted()
    {
        var team = await NewTeamAsync();
        var created = await NewCustomerAsync(team);
        var url = $"{team.Url}/customers/{created.Id}";

        var updated = await ReadAsync<CustomerDto>(await team.Admin.Http.PutAsJsonAsync(url, new
        {
            companyName = " Northwind Ltd ",
            status = "Inactive",
            phone = "+90 555",
            address = "Izmir",
            industry = "Retail",
            email = ""
        }, Ct));

        Assert.Equal(("Northwind Ltd", CustomerStatus.Inactive, "+90 555", "Izmir", "Retail", null, null),
            (updated.CompanyName, updated.Status, updated.Phone, updated.Address, updated.Industry, updated.Email, updated.Notes));
        Assert.Equal(updated, await GetAsync<CustomerDto>(team.Member, url));
        Assert.Equal(HttpStatusCode.NoContent, (await team.Owner.Http.DeleteAsync(url, Ct)).StatusCode);
        await AssertProblemAsync(await team.Owner.Http.GetAsync(url, Ct), HttpStatusCode.NotFound, "customer_not_found");
    }

    [Fact]
    public async Task Invalid_or_duplicate_customers_are_rejected()
    {
        var team = await NewTeamAsync();
        await NewCustomerAsync(team, "Taken");

        foreach (var body in new object[]
                 {
                     CustomerBody(" "), CustomerBody("Taken"), new { companyName = "No status" },
                     new { companyName = "Bad mail", status = "Active", email = "nope" }
                 })
            await AssertProblemAsync(await team.Owner.Http.PostAsJsonAsync($"{team.Url}/customers", body, Ct),
                HttpStatusCode.BadRequest, "validation_failed");
    }

    [Fact]
    public async Task A_customer_with_projects_cannot_be_deleted_only_archived()
    {
        var team = await NewTeamAsync();
        var customer = await NewCustomerAsync(team);
        var url = $"{team.Url}/customers/{customer.Id}";
        var project = await ReadAsync<ProjectDto>(await team.Owner.Http.PostAsJsonAsync($"{team.Url}/projects",
            ProjectBody("Site", team.Owner, customerId: customer.Id), Ct), HttpStatusCode.Created);

        await AssertProblemAsync(await team.Owner.Http.DeleteAsync(url, Ct), HttpStatusCode.Conflict, "customer_has_projects");
        Assert.Equal(HttpStatusCode.NoContent, (await team.Owner.Http.PostAsync($"{url}/archive", null, Ct)).StatusCode);

        Assert.Empty((await GetAsync<PagedResult<CustomerListItem>>(team.Owner, $"{team.Url}/customers")).Items);
        Assert.Empty(await GetAsync<List<CustomerOption>>(team.Owner, $"{team.Url}/customers/options"));
        Assert.Equal(1, Assert.Single((await GetAsync<PagedResult<CustomerListItem>>(
            team.Owner, $"{team.Url}/customers?archived=true")).Items).ProjectCount);
        Assert.Equal("Northwind", (await GetAsync<ProjectDto>(team.Owner, $"{team.Url}/projects/{project.Id}")).CustomerName);

        // The project keeps its archived customer when edited, but new ones cannot choose it.
        Assert.Equal(HttpStatusCode.OK, (await team.Owner.Http.PutAsJsonAsync($"{team.Url}/projects/{project.Id}",
            ProjectBody("Site 2", team.Owner, customerId: customer.Id), Ct)).StatusCode);
        await AssertProblemAsync(await team.Owner.Http.PostAsJsonAsync($"{team.Url}/projects",
            ProjectBody("New", team.Owner, customerId: customer.Id), Ct), HttpStatusCode.BadRequest, "validation_failed");

        await team.Owner.Http.PostAsync($"{url}/restore", null, Ct);
        Assert.Single((await GetAsync<PagedResult<CustomerListItem>>(team.Owner, $"{team.Url}/customers")).Items);
    }

    [Fact]
    public async Task Lists_are_searched_filtered_sorted_and_paged()
    {
        var team = await NewTeamAsync();
        foreach (var body in new[]
                 {
                     CustomerBody("Işık Çözüm", "Active", "Ayşe"), CustomerBody("Beta", "Lead", industry: "Üretim"),
                     CustomerBody("alfa", "Active"), CustomerBody("Gamma_100%", "Inactive"), CustomerBody("Delta", "Active")
                 })
            Assert.Equal(HttpStatusCode.Created,
                (await team.Owner.Http.PostAsJsonAsync($"{team.Url}/customers", body, Ct)).StatusCode);

        async Task<string> Names(string query)
        {
            var page = await GetAsync<PagedResult<CustomerListItem>>(team.Member, $"{team.Url}/customers?{query}");
            return $"{string.Join(',', page.Items.Select(c => c.CompanyName))}|{page.Total}";
        }

        Assert.Equal("alfa,Beta|5", await Names("pageSize=2"));
        Assert.Equal("Delta,Gamma_100%|5", await Names("pageSize=2&page=2"));
        Assert.Equal("Işık Çözüm|5", await Names("pageSize=2&page=3"));
        Assert.Equal("Işık Çözüm,Gamma_100%|5", await Names("pageSize=2&descending=true"));
        Assert.Equal("Delta,Gamma_100%|5", await Names("pageSize=2&sort=CreatedAt&descending=true"));
        Assert.Equal("alfa,Delta,Işık Çözüm|3", await Names("status=Active"));
        foreach (var term in new[] { "ISIK", "ışık", "IŞIK", "isik cozum", "ayse" })
            Assert.Equal("Işık Çözüm|1", await Names($"search={Uri.EscapeDataString(term)}"));
        Assert.Equal("Beta|1", await Names("search=uretim"));
        // Wildcards are ordinary characters.
        Assert.Equal("Gamma_100%|1", await Names("search=" + Uri.EscapeDataString("0%")));
        Assert.Equal("Gamma_100%|1", await Names("search=_"));

        foreach (var bad in new[] { "page=0", "pageSize=101", "status=Nope", "search=" + new string('x', 101) })
            Assert.Equal(HttpStatusCode.BadRequest, (await team.Owner.Http.GetAsync($"{team.Url}/customers?{bad}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Members_can_only_read_customers()
    {
        var team = await NewTeamAsync();
        var url = $"{team.Url}/customers/{(await NewCustomerAsync(team)).Id}";
        HttpResponseMessage[] refused =
        [
            await team.Member.Http.PostAsJsonAsync($"{team.Url}/customers", CustomerBody("X"), Ct),
            await team.Member.Http.PutAsJsonAsync(url, CustomerBody("X"), Ct),
            await team.Member.Http.PostAsync($"{url}/archive", null, Ct),
            await team.Member.Http.PostAsync($"{url}/restore", null, Ct),
            await team.Member.Http.DeleteAsync(url, Ct)
        ];
        foreach (var response in refused)
            await AssertProblemAsync(response, HttpStatusCode.Forbidden, "forbidden");
    }
}

public sealed class ProjectEndpointTests(ApiFixture api) : WorkTestBase(api)
{
    [Fact]
    public async Task Projects_can_be_created_updated_and_deleted_while_empty()
    {
        var team = await NewTeamAsync();
        var customer = await NewCustomerAsync(team);
        var project = await ReadAsync<ProjectDto>(await team.Admin.Http.PostAsJsonAsync($"{team.Url}/projects",
            ProjectBody("Site", team.Member, [team.Admin], customer.Id, "Planned", "Urgent", Today, Today.AddDays(9)), Ct),
            HttpStatusCode.Created);

        // The lead is on the team without being listed.
        Assert.Equal(new[] { team.Admin.Id, team.Member.Id }.Order(), project.Team.Select(p => p.Id).Order());
        Assert.Equal(("Northwind", 0, new ProjectPermissions(true, true, true)),
            (project.CustomerName, project.Tasks.Progress, project.Can));

        var url = $"{team.Url}/projects/{project.Id}";
        var updated = await ReadAsync<ProjectDto>(
            await team.Admin.Http.PutAsJsonAsync(url, ProjectBody("Site v2", team.Admin, status: "OnHold"), Ct));
        Assert.Equal(("Site v2", null, 1), (updated.Name, updated.CustomerId, updated.Team.Count));

        Assert.Equal(HttpStatusCode.NoContent, (await team.Admin.Http.DeleteAsync(url, Ct)).StatusCode);
        await AssertProblemAsync(await team.Admin.Http.GetAsync(url, Ct), HttpStatusCode.NotFound, "project_not_found");
    }

    [Fact]
    public async Task A_project_with_tasks_cannot_be_deleted()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team);
        var task = await NewTaskAsync(team, project.Id, "Keep me");
        await team.Owner.Http.PostAsync($"{team.Url}/tasks/{task.Id}/archive", null, Ct);

        await AssertProblemAsync(await team.Owner.Http.DeleteAsync($"{team.Url}/projects/{project.Id}", Ct),
            HttpStatusCode.Conflict, "project_has_tasks");
    }

    [Fact]
    public async Task Progress_and_overdue_counts_come_from_the_tasks()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team);
        await NewTaskAsync(team, project.Id, "late", due: Today.AddDays(-2));
        await NewTaskAsync(team, project.Id, "today", status: "InProgress", due: Today);
        await NewTaskAsync(team, project.Id, "done late", status: "Done", due: Today.AddDays(-2));
        var archived = await NewTaskAsync(team, project.Id, "archived", due: Today.AddDays(-2));
        await team.Owner.Http.PostAsync($"{team.Url}/tasks/{archived.Id}/archive", null, Ct);

        var expected = new TaskStats(3, 1, 1, 0, 1, 1);
        var url = $"{team.Url}/projects";
        Assert.Equal(expected, (await GetAsync<ProjectDto>(team.Member, $"{url}/{project.Id}")).Tasks);
        Assert.Equal(expected, Assert.Single((await GetAsync<PagedResult<ProjectListItem>>(team.Member, url)).Items).Tasks);
        Assert.Equal(33, expected.Progress);

        // East of Greenwich the next day has begun already; an absurd date is ignored.
        async Task<int> Overdue(DateOnly today) =>
            (await GetAsync<ProjectDto>(team.Member, $"{url}/{project.Id}?today={today:yyyy-MM-dd}")).Tasks.Overdue;
        Assert.Equal(2, await Overdue(Today.AddDays(1)));
        Assert.Equal(1, await Overdue(Today.AddDays(400)));
    }

    [Fact]
    public async Task The_lead_may_edit_the_project_but_not_appoint_another_lead()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Member, team.Admin);
        var url = $"{team.Url}/projects/{project.Id}";

        Assert.Equal(new ProjectPermissions(false, true, true), (await GetAsync<ProjectDto>(team.Member, url)).Can);
        Assert.Equal(HttpStatusCode.OK,
            (await team.Member.Http.PutAsJsonAsync(url, ProjectBody("By lead", team.Member, [team.Admin]), Ct)).StatusCode);
        await AssertProblemAsync(await team.Member.Http.PutAsJsonAsync(url, ProjectBody("By lead", team.Admin), Ct),
            HttpStatusCode.Forbidden, "forbidden");
        await AssertProblemAsync(await team.Member.Http.DeleteAsync(url, Ct), HttpStatusCode.Forbidden, "forbidden");
        await AssertProblemAsync(
            await team.Member.Http.PostAsJsonAsync($"{team.Url}/projects", ProjectBody("Own", team.Member), Ct),
            HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Team_members_and_others_cannot_edit_a_project()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Owner, team.Member);
        await AssertProblemAsync(await team.Member.Http.PutAsJsonAsync($"{team.Url}/projects/{project.Id}",
            ProjectBody("Mine", team.Owner), Ct), HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Leaving_the_team_or_the_workspace_releases_open_tasks()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Owner, team.Member, team.Admin);
        var open = await NewTaskAsync(team, project.Id, "open", team.Member);
        var done = await NewTaskAsync(team, project.Id, "done", team.Member, "Done");
        async Task<Guid?> Assignee(TaskDto t) => (await GetAsync<TaskDetailDto>(team.Owner, $"{team.Url}/tasks/{t.Id}")).Task.Assignee?.Id;

        await ReadAsync<ProjectDto>(await team.Owner.Http.PutAsJsonAsync(
            $"{team.Url}/projects/{project.Id}", ProjectBody("Smaller", team.Owner, [team.Admin]), Ct));
        Assert.Null(await Assignee(open));
        Assert.Equal(team.Member.Id, await Assignee(done));

        Assert.Equal(HttpStatusCode.NoContent, (await RemoveAsync(team.Owner, team, team.Member)).StatusCode);
        Assert.Null(await Assignee(done));
    }

    [Fact]
    public async Task Someone_who_leads_a_project_cannot_be_removed_from_the_workspace()
    {
        var team = await NewTeamAsync();
        await NewProjectAsync(team, team.Member);
        await AssertProblemAsync(await RemoveAsync(team.Owner, team, team.Member), HttpStatusCode.Conflict, "leads_projects");
    }

    [Fact]
    public async Task Projects_are_searched_and_filtered()
    {
        var team = await NewTeamAsync();
        var customer = await NewCustomerAsync(team, "Şeker A.Ş.");
        foreach (var body in new[]
                 {
                     ProjectBody("Web", team.Owner, customerId: customer.Id, status: "Active", priority: "High", due: Today.AddDays(5)),
                     ProjectBody("Mobile", team.Owner, status: "Planned", priority: "Low", due: Today),
                     ProjectBody("No date", team.Owner, status: "Active", priority: "Low")
                 })
            Assert.Equal(HttpStatusCode.Created, (await team.Owner.Http.PostAsJsonAsync($"{team.Url}/projects", body, Ct)).StatusCode);

        async Task<string> Names(string query) => string.Join(',',
            (await GetAsync<PagedResult<ProjectListItem>>(team.Member, $"{team.Url}/projects?{query}")).Items.Select(p => p.Name));

        Assert.Equal("Web", await Names("search=seker"));
        Assert.Equal("Web", await Names($"customerId={customer.Id}"));
        Assert.Equal("No date,Web", await Names("status=Active"));
        Assert.Equal("Mobile,No date", await Names("priority=Low"));
        Assert.Equal("Mobile,Web,No date", await Names("sort=DueDate"));
        Assert.Equal("Web,Mobile,No date", await Names("sort=DueDate&descending=true"));
    }

    [Fact]
    public async Task Invalid_projects_are_rejected()
    {
        var team = await NewTeamAsync();
        foreach (var body in new object[]
                 {
                     ProjectBody("", team.Owner), new { name = "No lead", status = "Active", priority = "Low" },
                     ProjectBody("Dates", team.Owner, start: Today, due: Today.AddDays(-1))
                 })
            await AssertProblemAsync(await team.Owner.Http.PostAsJsonAsync($"{team.Url}/projects", body, Ct),
                HttpStatusCode.BadRequest, "validation_failed");
    }
}

public sealed class TaskEndpointTests(ApiFixture api) : WorkTestBase(api)
{
    private static object TaskBody(TaskDto t, string title, Account? assignee = null, uint? version = null) =>
        new { title, description = "Text", priority = "Low", assigneeId = assignee?.Id, labels = new[] { "ui" }, version = version ?? t.Version };

    [Fact]
    public async Task Tasks_can_be_created_updated_commented_archived_and_restored()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Owner, team.Member);
        var task = await NewTaskAsync(team, project.Id, "Draft", team.Member, due: Today);
        Assert.Equal((team.Member.Id, "api"), (task.Assignee!.Id, Assert.Single(task.Labels)));
        var url = $"{team.Url}/tasks/{task.Id}";

        var updated = await ReadAsync<TaskDto>(await team.Owner.Http.PutAsJsonAsync(url, TaskBody(task, "Final"), Ct));
        Assert.Equal(("Final", null, null), (updated.Title, updated.Assignee, updated.DueDate));

        var comment = await ReadAsync<CommentDto>(
            await team.Member.Http.PostAsJsonAsync($"{url}/comments", new { body = " <b>Hi</b> " }, Ct), HttpStatusCode.Created);
        var detail = await GetAsync<TaskDetailDto>(team.Member, url);
        Assert.Equal(("<b>Hi</b>", team.Member.Id), (comment.Body, comment.Author.Id));
        // PostgreSQL keeps microseconds, .NET counts in tenths of them.
        var stored = Assert.Single(detail.Comments);
        Assert.Equal(comment.CreatedAt, stored.CreatedAt, TimeSpan.FromMilliseconds(1));
        Assert.Equal((comment with { CreatedAt = stored.CreatedAt }, 1, "Text", team.Owner.Id),
            (stored, detail.Task.CommentCount, detail.Description, detail.CreatedBy.Id));

        Assert.Equal(HttpStatusCode.NoContent, (await team.Owner.Http.PostAsync($"{url}/archive", null, Ct)).StatusCode);
        Assert.Equal("", await ColumnAsync(team, project.Id, TaskItemStatus.ToDo));
        await AssertProblemAsync(
            await team.Owner.Http.PutAsJsonAsync(url, TaskBody(updated, "Late"), Ct), HttpStatusCode.Conflict, "task_archived");
        await team.Owner.Http.PostAsync($"{url}/restore", null, Ct);
        Assert.Equal("Final", await ColumnAsync(team, project.Id, TaskItemStatus.ToDo));
    }

    [Fact]
    public async Task Cards_keep_their_column_and_order()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team);
        var (a, b, c) = (await NewTaskAsync(team, project.Id, "a"), await NewTaskAsync(team, project.Id, "b"),
            await NewTaskAsync(team, project.Id, "c"));
        Assert.Equal("a b c", await ColumnAsync(team, project.Id, TaskItemStatus.ToDo));

        c = await ReadAsync<TaskDto>(await MoveAsync(team.Owner, team, c, "ToDo"));
        Assert.Equal("c a b", await ColumnAsync(team, project.Id, TaskItemStatus.ToDo));
        await ReadAsync<TaskDto>(await MoveAsync(team.Owner, team, c, "ToDo", a.Id));
        Assert.Equal("a c b", await ColumnAsync(team, project.Id, TaskItemStatus.ToDo));

        a = await ReadAsync<TaskDto>(await MoveAsync(team.Owner, team, a, "Done"));
        Assert.NotNull(a.CompletedAt);
        await ReadAsync<TaskDto>(await MoveAsync(team.Owner, team, b, "Done", a.Id));
        Assert.Equal("c", await ColumnAsync(team, project.Id, TaskItemStatus.ToDo));
        Assert.Equal("a b", await ColumnAsync(team, project.Id, TaskItemStatus.Done));

        a = await ReadAsync<TaskDto>(await MoveAsync(team.Owner, team, a, "Review"));
        Assert.Null(a.CompletedAt);
    }

    [Fact]
    public async Task Order_survives_many_moves_into_the_same_gap()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team);
        var top = await NewTaskAsync(team, project.Id, "top");
        var ids = new List<Guid>();
        foreach (var name in new[] { "x", "y" })
            ids.Add((await NewTaskAsync(team, project.Id, name)).Id);

        for (var i = 0; i < 45; i++)
        {
            var mover = (await GetAsync<List<TaskDto>>(team.Owner, $"{team.Url}/projects/{project.Id}/tasks"))[2];
            await ReadAsync<TaskDto>(await MoveAsync(team.Owner, team, mover, "ToDo", top.Id));
            var order = (await GetAsync<List<TaskDto>>(team.Owner, $"{team.Url}/projects/{project.Id}/tasks")).Select(t => t.Id);
            Assert.Equal([top.Id, mover.Id, ids.Single(id => id != mover.Id)], order);
        }
    }

    [Fact]
    public async Task Stale_changes_are_refused_instead_of_overwriting()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team);
        var task = await NewTaskAsync(team, project.Id, "Shared");
        var anchor = await NewTaskAsync(team, project.Id, "Anchor");
        var url = $"{team.Url}/tasks/{task.Id}";
        await ReadAsync<TaskDto>(await team.Admin.Http.PutAsJsonAsync(url, TaskBody(task, "First"), Ct));

        await AssertProblemAsync(await team.Owner.Http.PutAsJsonAsync(url, TaskBody(task, "Second"), Ct),
            HttpStatusCode.Conflict, "changed_meanwhile");
        await AssertProblemAsync(await MoveAsync(team.Owner, team, task, "Done"), HttpStatusCode.Conflict, "changed_meanwhile");

        await ReadAsync<TaskDto>(await MoveAsync(team.Admin, team, anchor, "Review"));
        var current = (await GetAsync<TaskDetailDto>(team.Owner, url)).Task;
        await AssertProblemAsync(await MoveAsync(team.Owner, team, current, "ToDo", anchor.Id),
            HttpStatusCode.Conflict, "changed_meanwhile");
        Assert.Equal("First", (await GetAsync<TaskDetailDto>(team.Owner, url)).Task.Title);
    }

    [Fact]
    public async Task Concurrent_moves_of_one_card_succeed_once_and_of_many_cards_all_succeed()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team);
        var tasks = new List<TaskDto>();
        for (var i = 0; i < 6; i++)
            tasks.Add(await NewTaskAsync(team, project.Id, $"t{i}"));

        var all = await Task.WhenAll(tasks.Select(t => MoveAsync(team.Owner, team, t, "Review")));
        Assert.All(all, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        await using var db = Api.NewDbContext(team.Id);
        Assert.Equal(6, (await db.Tasks.Where(t => t.ProjectId == project.Id).Select(t => t.Position).ToListAsync(Ct)).Distinct().Count());

        var card = await NewTaskAsync(team, project.Id, "contested");
        var contested = await Task.WhenAll(
            new[] { "InProgress", "Review", "Done", "InProgress" }.Select(s => MoveAsync(team.Admin, team, card, s)));
        Assert.Single(contested, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(3, contested.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Members_outside_the_team_can_only_read()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Owner);
        var task = await NewTaskAsync(team, project.Id, "Private work");
        var url = $"{team.Url}/tasks/{task.Id}";

        var detail = await GetAsync<TaskDetailDto>(team.Member, url);
        Assert.Equal(new TaskPermissions(false, false, false, false), detail.Can);
        HttpResponseMessage[] refused =
        [
            await CreateTaskRawAsync(team.Member, team, project.Id, "x"),
            await team.Member.Http.PutAsJsonAsync(url, TaskBody(task, "x"), Ct),
            await MoveAsync(team.Member, team, task, "Done"),
            await team.Member.Http.PostAsJsonAsync($"{url}/comments", new { body = "x" }, Ct),
            await team.Member.Http.PostAsync($"{url}/archive", null, Ct)
        ];
        foreach (var response in refused)
            await AssertProblemAsync(response, HttpStatusCode.Forbidden, "forbidden");
    }

    /// <summary>A team of an owner, an admin and a member, with one task assigned to the member.</summary>
    private async Task<(Team Team, ProjectDto Project, TaskDto Mine)> NewMemberTaskAsync()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Owner, team.Member, team.Admin);
        return (team, project, await NewTaskAsync(team, project.Id, "Mine", team.Member, due: Today));
    }

    [Fact]
    public async Task Team_members_add_unassigned_tasks_move_their_own_and_comment()
    {
        var (team, project, mine) = await NewMemberTaskAsync();

        var created = await ReadAsync<TaskDto>(
            await CreateTaskRawAsync(team.Member, team, project.Id, "Idea"), HttpStatusCode.Created);
        Assert.Equal((null, TaskItemStatus.ToDo), (created.Assignee, created.Status));

        var moved = await ReadAsync<TaskDto>(await MoveAsync(team.Member, team, mine, "Review"));
        Assert.Equal((TaskItemStatus.Review, team.Member.Id), (moved.Status, moved.Assignee!.Id));

        // Comments are open on every task of the project, not only on one's own.
        foreach (var task in new[] { mine, created })
            await ReadAsync<CommentDto>(await team.Member.Http.PostAsJsonAsync(
                $"{team.Url}/tasks/{task.Id}/comments", new { body = "Hi" }, Ct), HttpStatusCode.Created);

        async Task<TaskPermissions> Can(TaskDto t) => (await GetAsync<TaskDetailDto>(team.Member, $"{team.Url}/tasks/{t.Id}")).Can;
        Assert.Equal(new TaskPermissions(Edit: false, Move: true, Comment: true, Archive: false), await Can(mine));
        Assert.Equal(new TaskPermissions(Edit: false, Move: false, Comment: true, Archive: false), await Can(created));
    }

    [Fact]
    public async Task Team_members_cannot_change_any_field_alone_or_in_combination()
    {
        var (team, project, mine) = await NewMemberTaskAsync();
        var own = await ReadAsync<TaskDto>(
            await CreateTaskRawAsync(team.Member, team, project.Id, "Created by the member"), HttpStatusCode.Created);
        var before = await team.Owner.Http.GetStringAsync($"{team.Url}/projects/{project.Id}/tasks", Ct);
        var history = (await GetAsync<PagedResult<Application.Activity.ActivityDto>>(team.Owner, $"{team.Url}/activity")).Total;

        foreach (var task in new[] { mine, own })
        {
            Dictionary<string, object?> Unchanged() => new()
            {
                ["title"] = task.Title,
                ["priority"] = "High",
                ["assigneeId"] = task.Assignee?.Id,
                ["dueDate"] = task.DueDate,
                ["labels"] = task.Labels,
                ["version"] = task.Version
            };
            var changes = new Dictionary<string, object?>
            {
                ["title"] = "Changed",
                ["description"] = "Changed",
                ["priority"] = "Low",
                ["startDate"] = Today.AddDays(-1),
                ["dueDate"] = Today.AddDays(30),
                ["labels"] = new[] { "changed" },
                ["assigneeId"] = team.Admin.Id
            };
            var bodies = changes.Select(c => new Dictionary<string, object?>(Unchanged()) { [c.Key] = c.Value }).ToList();
            bodies.Add(Unchanged()); // Even a request that changes nothing.
            bodies.Add(new Dictionary<string, object?>(Unchanged()) { ["assigneeId"] = null });
            // A permitted change next to forbidden ones does not open the door.
            bodies.Add(new Dictionary<string, object?>(changes) { ["version"] = task.Version, ["status"] = "Review", ["position"] = 1 });

            foreach (var body in bodies)
                await AssertProblemAsync(await team.Member.Http.PutAsJsonAsync($"{team.Url}/tasks/{task.Id}", body, Ct),
                    HttpStatusCode.Forbidden, "forbidden");
        }

        Assert.Equal(before, await team.Owner.Http.GetStringAsync($"{team.Url}/projects/{project.Id}/tasks", Ct));
        Assert.Equal(history, (await GetAsync<PagedResult<Application.Activity.ActivityDto>>(team.Owner, $"{team.Url}/activity")).Total);
    }

    [Fact]
    public async Task Extra_fields_in_a_move_change_nothing_but_status_and_place()
    {
        var (team, _, mine) = await NewMemberTaskAsync();

        var moved = await ReadAsync<TaskDto>(await team.Member.Http.PostAsJsonAsync($"{team.Url}/tasks/{mine.Id}/move", new
        {
            status = "InProgress",
            version = mine.Version,
            title = "Changed",
            description = "Changed",
            priority = "Low",
            dueDate = Today.AddDays(30),
            assigneeId = team.Admin.Id,
            labels = new[] { "changed" },
            archivedAt = DateTimeOffset.UtcNow
        }, Ct));

        Assert.Equal(TaskItemStatus.InProgress, moved.Status);
        Assert.Equal((mine.Title, mine.Priority, mine.DueDate, mine.Assignee), (moved.Title, moved.Priority, moved.DueDate, moved.Assignee));
        Assert.Equal(mine.Labels, moved.Labels);
        var detail = await GetAsync<TaskDetailDto>(team.Owner, $"{team.Url}/tasks/{mine.Id}");
        Assert.Equal((null, null), (detail.Description, detail.ArchivedAt));
    }

    [Fact]
    public async Task Team_members_cannot_move_tasks_of_others_or_unassigned_ones()
    {
        var (team, project, _) = await NewMemberTaskAsync();
        var others = await NewTaskAsync(team, project.Id, "Admin's", team.Admin);
        var free = await ReadAsync<TaskDto>(
            await CreateTaskRawAsync(team.Member, team, project.Id, "Created by the member"), HttpStatusCode.Created);

        foreach (var task in new[] { others, free })
            foreach (var status in new[] { "Done", "ToDo" }) // Another column, and only another place in the same one.
                await AssertProblemAsync(await MoveAsync(team.Member, team, task, status), HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Team_members_cannot_create_tasks_that_are_assigned_or_under_way()
    {
        var (team, project, _) = await NewMemberTaskAsync();
        HttpResponseMessage[] refused =
        [
            await CreateTaskRawAsync(team.Member, team, project.Id, "x", team.Member),
            await CreateTaskRawAsync(team.Member, team, project.Id, "x", team.Admin),
            await CreateTaskRawAsync(team.Member, team, project.Id, "x", status: "Done"),
            await CreateTaskRawAsync(team.Member, team, project.Id, "x", team.Member, "InProgress")
        ];
        foreach (var response in refused)
            await AssertProblemAsync(response, HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal("Mine", await ColumnAsync(team, project.Id, TaskItemStatus.ToDo));
    }

    [Fact]
    public async Task Team_members_can_neither_archive_restore_nor_delete_even_their_own_tasks()
    {
        var (team, project, mine) = await NewMemberTaskAsync();
        var own = await ReadAsync<TaskDto>(
            await CreateTaskRawAsync(team.Member, team, project.Id, "Created by the member"), HttpStatusCode.Created);
        foreach (var task in new[] { mine, own })
        {
            var url = $"{team.Url}/tasks/{task.Id}";
            await AssertProblemAsync(await team.Member.Http.PostAsync($"{url}/archive", null, Ct), HttpStatusCode.Forbidden, "forbidden");
            Assert.Equal(HttpStatusCode.MethodNotAllowed, (await team.Member.Http.DeleteAsync(url, Ct)).StatusCode);
            await team.Owner.Http.PostAsync($"{url}/archive", null, Ct);
            await AssertProblemAsync(await team.Member.Http.PostAsync($"{url}/restore", null, Ct), HttpStatusCode.Forbidden, "forbidden");
        }
    }

    [Fact]
    public async Task Being_unassigned_ends_the_right_to_move_at_once()
    {
        var (team, _, mine) = await NewMemberTaskAsync();
        var reassigned = await ReadAsync<TaskDto>(await team.Owner.Http.PutAsJsonAsync(
            $"{team.Url}/tasks/{mine.Id}", TaskBody(mine, "Mine", team.Admin), Ct));

        await AssertProblemAsync(await MoveAsync(team.Member, team, reassigned, "Done"), HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Owner_admin_and_project_lead_manage_tasks_completely()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Member, team.Admin); // Led by someone with the member role.

        foreach (var who in new[] { team.Owner, team.Admin, team.Member })
        {
            var task = await ReadAsync<TaskDto>(
                await CreateTaskRawAsync(who, team, project.Id, "Task", team.Member, "Review"), HttpStatusCode.Created);
            var url = $"{team.Url}/tasks/{task.Id}";
            task = await ReadAsync<TaskDto>(await who.Http.PutAsJsonAsync(url, TaskBody(task, "Edited", team.Admin), Ct));
            Assert.Equal(("Edited", team.Admin.Id), (task.Title, task.Assignee!.Id));
            await ReadAsync<TaskDto>(await MoveAsync(who, team, task, "Done"));
            Assert.Equal(new TaskPermissions(true, true, true, true), (await GetAsync<TaskDetailDto>(who, url)).Can);
            Assert.Equal(HttpStatusCode.NoContent, (await who.Http.PostAsync($"{url}/archive", null, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await who.Http.PostAsync($"{url}/restore", null, Ct)).StatusCode);
        }

        // Leading one project gives no rights in another.
        var other = await NewProjectAsync(team, team.Owner, team.Member);
        await AssertProblemAsync(await CreateTaskRawAsync(team.Member, team, other.Id, "x", team.Member),
            HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Losing_the_lead_ends_the_right_to_manage_tasks_at_once()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Member, team.Admin);
        var task = await NewTaskAsync(team, project.Id, "Task");
        await ReadAsync<ProjectDto>(await team.Owner.Http.PutAsJsonAsync($"{team.Url}/projects/{project.Id}",
            ProjectBody("Handed over", team.Admin, [team.Member]), Ct));

        await AssertProblemAsync(
            await team.Member.Http.PutAsJsonAsync($"{team.Url}/tasks/{task.Id}", TaskBody(task, "Task", team.Member), Ct),
            HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Tasks_go_only_to_people_on_the_project_team()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Owner);
        await AssertProblemAsync(await CreateTaskRawAsync(team.Owner, team, project.Id, "x", team.Member),
            HttpStatusCode.BadRequest, "validation_failed");
        var task = await NewTaskAsync(team, project.Id, "y");
        await AssertProblemAsync(
            await team.Owner.Http.PutAsJsonAsync($"{team.Url}/tasks/{task.Id}", TaskBody(task, "y", team.Member), Ct),
            HttpStatusCode.BadRequest, "validation_failed");
    }

    [Fact]
    public async Task My_tasks_contain_only_current_work_of_the_caller()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Owner, team.Member);
        await NewTaskAsync(team, project.Id, "someone else's", team.Owner);
        await NewTaskAsync(team, project.Id, "later", team.Member, due: Today.AddDays(3));
        await NewTaskAsync(team, project.Id, "late", team.Member, due: Today.AddDays(-3));
        await NewTaskAsync(team, project.Id, "undated", team.Member);
        await NewTaskAsync(team, project.Id, "finished", team.Member, "Done", Today);
        var old = await NewTaskAsync(team, project.Id, "finished long ago", team.Member, "Done");
        await using (var db = Api.NewDbContext(team.Id))
        {
            await db.Tasks.Where(t => t.Id == old.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.CompletedAt, DateTimeOffset.UtcNow.AddDays(-31)), Ct);
        }

        var mine = await GetAsync<List<TaskDto>>(team.Member, $"{team.Url}/my-tasks");
        Assert.Equal(["late", "finished", "later", "undated"], mine.Select(t => t.Title));
        Assert.All(mine, t => Assert.Equal(project.Name, t.ProjectName));
    }

    [Fact]
    public async Task Invalid_tasks_are_rejected()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team);
        var task = await NewTaskAsync(team, project.Id, "ok");
        HttpResponseMessage[] responses =
        [
            await CreateTaskRawAsync(team.Owner, team, project.Id, " "),
            await team.Owner.Http.PostAsJsonAsync($"{team.Url}/projects/{project.Id}/tasks",
                new { title = "x", priority = "Low", startDate = Today, dueDate = Today.AddDays(-1) }, Ct),
            await team.Owner.Http.PostAsJsonAsync($"{team.Url}/projects/{project.Id}/tasks",
                new { title = "x", priority = "Low", labels = new[] { new string('l', 31) } }, Ct),
            await team.Owner.Http.PostAsJsonAsync($"{team.Url}/tasks/{task.Id}/move", new { status = "Done" }, Ct),
            await team.Owner.Http.PostAsJsonAsync($"{team.Url}/tasks/{task.Id}/comments", new { body = " " }, Ct)
        ];
        foreach (var response in responses)
            await AssertProblemAsync(response, HttpStatusCode.BadRequest, "validation_failed");
    }
}

public sealed class WorkIsolationTests(ApiFixture api) : WorkTestBase(api)
{
    [Fact]
    public async Task Records_of_another_tenant_are_unreachable_through_either_workspace()
    {
        var (a, b) = (await NewTeamAsync(), await NewTeamAsync());
        var customer = await NewCustomerAsync(b);
        var project = await NewProjectAsync(b);
        var task = await NewTaskAsync(b, project.Id, "Secret");
        string[] paths =
        [
            $"customers/{customer.Id}", $"projects/{project.Id}", $"projects/{project.Id}/tasks", $"tasks/{task.Id}"
        ];

        foreach (var path in paths)
        {
            // Through B's workspace: not a member. Through A's own workspace: the record is not there.
            await AssertProblemAsync(
                await a.Owner.Http.GetAsync($"{b.Url}/{path}", Ct), HttpStatusCode.NotFound, "workspace_not_found");
            Assert.Equal(HttpStatusCode.NotFound, (await a.Owner.Http.GetAsync($"{a.Url}/{path}", Ct)).StatusCode);
        }

        HttpResponseMessage[] writes =
        [
            await a.Owner.Http.PutAsJsonAsync($"{a.Url}/customers/{customer.Id}", CustomerBody("Hijacked"), Ct),
            await a.Owner.Http.DeleteAsync($"{a.Url}/customers/{customer.Id}", Ct),
            await a.Owner.Http.PutAsJsonAsync($"{a.Url}/projects/{project.Id}", ProjectBody("Hijacked", a.Owner), Ct),
            await a.Owner.Http.DeleteAsync($"{a.Url}/projects/{project.Id}", Ct),
            await CreateTaskRawAsync(a.Owner, a, project.Id, "Hijacked"),
            await MoveAsync(a.Owner, a, task, "Done"),
            await a.Owner.Http.PostAsync($"{a.Url}/tasks/{task.Id}/archive", null, Ct),
            await a.Owner.Http.PostAsJsonAsync($"{a.Url}/tasks/{task.Id}/comments", new { body = "Hi" }, Ct)
        ];
        Assert.All(writes, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Equal("Secret", await ColumnAsync(b, project.Id, TaskItemStatus.ToDo));

        Assert.Equal(0, (await GetAsync<PagedResult<CustomerListItem>>(a.Owner, $"{a.Url}/customers")).Total);
        Assert.Equal(0, (await GetAsync<PagedResult<ProjectListItem>>(a.Owner, $"{a.Url}/projects")).Total);
    }

    [Fact]
    public async Task Relations_cannot_point_into_another_tenant()
    {
        var (a, b) = (await NewTeamAsync(), await NewTeamAsync());
        var foreignCustomer = await NewCustomerAsync(b);
        var foreignProject = await NewProjectAsync(b);
        var foreignTask = await NewTaskAsync(b, foreignProject.Id, "Foreign");
        var project = await NewProjectAsync(a);
        var task = await NewTaskAsync(a, project.Id, "Own");

        foreach (var body in new[]
                 {
                     ProjectBody("P1", a.Owner, customerId: foreignCustomer.Id), ProjectBody("P2", b.Owner),
                     ProjectBody("P3", a.Owner, [b.Member])
                 })
            await AssertProblemAsync(await a.Owner.Http.PostAsJsonAsync($"{a.Url}/projects", body, Ct),
                HttpStatusCode.BadRequest, "validation_failed");
        await AssertProblemAsync(await CreateTaskRawAsync(a.Owner, a, project.Id, "x", b.Member),
            HttpStatusCode.BadRequest, "validation_failed");
        await AssertProblemAsync(await MoveAsync(a.Owner, a, task, "ToDo", foreignTask.Id),
            HttpStatusCode.Conflict, "changed_meanwhile");
    }

    [Fact]
    public async Task Demo_data_goes_into_its_own_workspace_and_only_once()
    {
        var team = await NewTeamAsync();
        for (var run = 0; run < 2; run++)
        {
            var tenant = new TenantContext();
            await using var db = Api.NewDbContext(tenant);
            await new DemoSeeder(db, tenant, new PasswordService(), TimeProvider.System, NullLogger<DemoSeeder>.Instance)
                .SeedAsync("demo-test-password", Ct);
        }

        await using var plain = Api.NewDbContext();
        var demoId = (await plain.Workspaces.SingleAsync(w => w.Slug == DemoSeeder.WorkspaceSlug, Ct)).Id;
        await using var demo = Api.NewDbContext(demoId);
        Assert.Equal((5, 8, 20, 4), (await demo.Customers.CountAsync(Ct), await demo.Projects.CountAsync(Ct),
            await demo.Tasks.CountAsync(Ct), await demo.WorkspaceMembers.CountAsync(Ct)));
        Assert.Equal(4, (await demo.Tasks.Select(t => t.Status).Distinct().ToListAsync(Ct)).Count);
        await using var other = Api.NewDbContext(team.Id);
        Assert.False(await other.Customers.AnyAsync(Ct));
    }
}
