using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using FlowDesk.API.Realtime;
using FlowDesk.Application.Realtime;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace FlowDesk.IntegrationTests;

public sealed class RealtimeTests(ApiFixture api) : WorkTestBase(api)
{
    private sealed class Listener : IAsyncDisposable
    {
        private readonly Channel<JsonElement> _events = Channel.CreateUnbounded<JsonElement>();

        public required HubConnection Connection { get; init; }

        public void Start() => Connection.On<JsonElement>(WorkspaceHub.EventMethod, e => _events.Writer.TryWrite(e));

        public Task<bool> JoinAsync(Team team) => Connection.InvokeAsync<bool>("Join", team.Id, Ct);

        /// <summary>Waits for an event and returns it with everything that arrived before it.</summary>
        public async Task<List<JsonElement>> UntilAsync(RealtimeKind kind, Guid? projectId = null, Guid? taskId = null)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            var seen = new List<JsonElement>();
            while (true)
            {
                seen.Add(await _events.Reader.ReadAsync(timeout.Token));
                if (Is(seen[^1], kind, projectId, taskId))
                    return seen;
            }
        }

        public static bool Is(JsonElement e, RealtimeKind kind, Guid? projectId = null, Guid? taskId = null) =>
            e.GetProperty("kind").GetString() == kind.ToString()
            && (projectId is null || (e.GetProperty("projectId").TryGetGuid(out var p) && p == projectId))
            && (taskId is null || (e.GetProperty("taskId").TryGetGuid(out var t) && t == taskId));

        public ValueTask DisposeAsync() => Connection.DisposeAsync();
    }

    private async Task<Listener> ConnectAsync(Account? who)
    {
        var token = who?.Http.DefaultRequestHeaders.Authorization!.Parameter;
        var listener = new Listener
        {
            Connection = new HubConnectionBuilder()
                .WithUrl("https://localhost" + WorkspaceHub.Path, options =>
                {
                    options.HttpMessageHandlerFactory = _ => Api.Server.CreateHandler();
                    options.Transports = HttpTransportType.LongPolling;
                    options.AccessTokenProvider = () => Task.FromResult(token);
                })
                .Build()
        };
        listener.Start();
        await listener.Connection.StartAsync(Ct);
        return listener;
    }

    [Fact]
    public async Task Members_see_each_others_changes_without_their_content()
    {
        var team = await NewTeamAsync();
        await using var member = await ConnectAsync(team.Member);
        Assert.True(await member.JoinAsync(team));

        var project = await NewProjectAsync(team, team.Owner, team.Member);
        await member.UntilAsync(RealtimeKind.Project, project.Id);
        var task = await NewTaskAsync(team, project.Id, "Confidential title");
        var created = (await member.UntilAsync(RealtimeKind.Task, project.Id, task.Id))[^1];
        Assert.DoesNotContain("Confidential", created.ToString());
        Assert.Equal(new[] { "kind", "origin", "projectId", "taskId", "workspaceId" }, created.EnumerateObject().Select(p => p.Name).Order());

        task = await ReadAsync<Application.Tasks.TaskDto>(await MoveAsync(team.Owner, team, task, "Review"));
        await member.UntilAsync(RealtimeKind.Task, project.Id, task.Id);
        await MoveAsync(team.Owner, team, task, "Review"); // Order only
        await member.UntilAsync(RealtimeKind.Task, project.Id, task.Id);
        await team.Owner.Http.PostAsJsonAsync($"{team.Url}/tasks/{task.Id}/comments", new { body = "Hi" }, Ct);
        await member.UntilAsync(RealtimeKind.Task, project.Id, task.Id);
        await NewCustomerAsync(team);
        await member.UntilAsync(RealtimeKind.Customer);
    }

    [Fact]
    public async Task Notifications_reach_only_their_recipient_in_any_workspace()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Owner, team.Member);
        await using var member = await ConnectAsync(team.Member); // Has not joined any workspace.
        await using var admin = await ConnectAsync(team.Admin);
        await admin.JoinAsync(team);

        var task = await NewTaskAsync(team, project.Id, "For the member", team.Member);

        Assert.Single(await member.UntilAsync(RealtimeKind.Notification));
        Assert.DoesNotContain(await admin.UntilAsync(RealtimeKind.Task, taskId: task.Id), e => Listener.Is(e, RealtimeKind.Notification));
    }

    [Fact]
    public async Task Connecting_needs_a_valid_token_and_joining_a_membership()
    {
        await Assert.ThrowsAsync<HttpRequestException>(() => ConnectAsync(null));

        var (a, b) = (await NewTeamAsync(), await NewTeamAsync());
        await using var outsider = await ConnectAsync(a.Owner);
        Assert.False(await outsider.JoinAsync(b));
        Assert.True(await outsider.JoinAsync(a));

        // The event from A is the marker: nothing from B may arrive before it.
        await NewCustomerAsync(b);
        await NewCustomerAsync(a);
        Assert.All(await outsider.UntilAsync(RealtimeKind.Customer), e => Assert.Equal(a.Id, e.GetProperty("workspaceId").GetGuid()));
    }

    [Fact]
    public async Task Switching_workspaces_ends_the_previous_subscription()
    {
        var (a, b) = (await NewTeamAsync(), await NewTeamAsync());
        await JoinAsync(b.Owner, b.Id, a.Member, "Member");
        await using var listener = await ConnectAsync(a.Member);
        await listener.JoinAsync(a);
        await listener.JoinAsync(b);

        await NewCustomerAsync(a);
        await NewCustomerAsync(b);

        Assert.All(await listener.UntilAsync(RealtimeKind.Customer), e => Assert.Equal(b.Id, e.GetProperty("workspaceId").GetGuid()));
    }

    [Fact]
    public async Task Removed_members_are_cut_off_at_once_while_connected()
    {
        var team = await NewTeamAsync();
        await using var member = await ConnectAsync(team.Member);
        await using var admin = await ConnectAsync(team.Admin);
        await member.JoinAsync(team);
        await admin.JoinAsync(team);

        await RemoveAsync(team.Owner, team, team.Member);
        var last = await member.UntilAsync(RealtimeKind.AccessRevoked);
        Assert.Single(last); // Not even the news of their own removal went through the workspace group.

        await NewCustomerAsync(team);
        await admin.UntilAsync(RealtimeKind.Customer);
        Assert.False(await member.JoinAsync(team));

        // A message that only this person can get, sent later, proves nothing was queued in between.
        var other = await CreateWorkspaceAsync(team.Owner, "Other");
        await InviteAsync(team.Owner, other.Id, team.Member.Email);
        Assert.Single(await member.UntilAsync(RealtimeKind.Notification));
    }

    [Fact]
    public async Task Nothing_is_published_when_the_change_was_not_stored()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team);
        var task = await NewTaskAsync(team, project.Id, "Draft");
        await using var listener = await ConnectAsync(team.Admin);
        await listener.JoinAsync(team);

        Assert.Equal(HttpStatusCode.Conflict, (await MoveAsync(team.Owner, team, task, "Done", version: task.Version + 1)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await team.Owner.Http.PostAsJsonAsync($"{team.Url}/customers", CustomerBody(" "), Ct)).StatusCode);
        await NewCustomerAsync(team);

        Assert.Single(await listener.UntilAsync(RealtimeKind.Customer));
    }

    [Fact]
    public async Task Events_name_the_tab_that_caused_them()
    {
        var team = await NewTeamAsync();
        await using var listener = await ConnectAsync(team.Owner);
        await listener.JoinAsync(team);
        var tab = Guid.NewGuid();
        var request = new HttpRequestMessage(HttpMethod.Post, $"{team.Url}/customers") { Content = JsonContent.Create(CustomerBody("Mine")) };
        request.Headers.Add("X-Client-Id", tab.ToString());

        await team.Owner.Http.SendAsync(request, Ct);

        Assert.Equal(tab, (await listener.UntilAsync(RealtimeKind.Customer))[^1].GetProperty("origin").GetGuid());
    }
}
