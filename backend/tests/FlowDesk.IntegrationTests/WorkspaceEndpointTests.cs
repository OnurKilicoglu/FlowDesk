using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FlowDesk.API.Workspaces;
using FlowDesk.Application.Workspaces;
using FlowDesk.Domain.Workspaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FlowDesk.IntegrationTests;

public abstract class WorkspaceTestBase(ApiFixture api)
{
    protected static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;
    protected ApiFixture Api => api;

    protected sealed record Account(HttpClient Http, Guid Id, string Email);

    /// <summary>A workspace with one person in each role.</summary>
    protected sealed record Team(Guid Id, Account Owner, Account Admin, Account Member)
    {
        public string Url => $"/api/workspaces/{Id}";
    }

    protected async Task<Account> NewAccountAsync()
    {
        var http = api.NewClient();
        var session = await ApiFixture.RegisterAsync(http);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return new Account(http, session.User.Id, session.User.Email);
    }

    protected static async Task<WorkspaceDto> CreateWorkspaceAsync(Account account, string name = "Acme")
    {
        var response = await account.Http.PostAsJsonAsync("/api/workspaces", new { name }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<WorkspaceDto>(Json, Ct))!;
    }

    protected async Task<Team> NewTeamAsync()
    {
        var owner = await NewAccountAsync();
        var id = (await CreateWorkspaceAsync(owner)).Id;
        var (admin, member) = (await NewAccountAsync(), await NewAccountAsync());
        await JoinAsync(owner, id, admin, "Admin");
        await JoinAsync(owner, id, member, "Member");
        return new Team(id, owner, admin, member);
    }

    protected static async Task JoinAsync(Account inviter, Guid workspaceId, Account guest, string role)
    {
        var invitation = await InviteAsync(inviter, workspaceId, guest.Email, role);
        Assert.Equal(HttpStatusCode.OK, (await AcceptAsync(guest, invitation.Token)).StatusCode);
    }

    protected static async Task<CreatedInvitationDto> InviteAsync(
        Account inviter, Guid workspaceId, string email, string role = "Member")
    {
        var response = await InviteRawAsync(inviter, workspaceId, email, role);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CreatedInvitationDto>(Json, Ct))!;
    }

    protected static Task<HttpResponseMessage> InviteRawAsync(Account who, Guid workspaceId, string email, string role) =>
        who.Http.PostAsJsonAsync($"/api/workspaces/{workspaceId}/invitations", new { email, role }, Ct);

    protected static Task<HttpResponseMessage> AcceptAsync(Account who, string token) =>
        who.Http.PostAsJsonAsync("/api/invitations/accept", new { token }, Ct);

    protected static Task<HttpResponseMessage> SetRoleAsync(Account who, Team team, Account target, object? role) =>
        who.Http.PutAsJsonAsync($"{team.Url}/members/{target.Id}/role", new { role }, Ct);

    protected static Task<HttpResponseMessage> RemoveAsync(Account who, Team team, Account target) =>
        who.Http.DeleteAsync($"{team.Url}/members/{target.Id}", Ct);

    protected static Task<HttpResponseMessage> TransferAsync(Account who, Team team, Account target) =>
        who.Http.PostAsJsonAsync($"{team.Url}/transfer-ownership", new { userId = target.Id }, Ct);

    protected static async Task<Dictionary<Guid, WorkspaceRole>> RolesAsync(Account who, Team team) =>
        (await who.Http.GetFromJsonAsync<List<MemberDto>>($"{team.Url}/members", Json, Ct))!
        .ToDictionary(m => m.UserId, m => m.Role);

    protected static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("code").GetString());
    }
}

public sealed class WorkspaceEndpointTests(ApiFixture api) : WorkspaceTestBase(api)
{
    [Fact]
    public async Task Creating_a_workspace_makes_the_creator_its_owner()
    {
        var ada = await NewAccountAsync();

        var workspace = await CreateWorkspaceAsync(ada);

        Assert.Equal(WorkspaceRole.Owner, workspace.Role);
        await using var db = Api.NewDbContext(workspace.Id);
        var member = Assert.Single(await db.WorkspaceMembers.ToListAsync(Ct));
        Assert.Equal((ada.Id, WorkspaceRole.Owner), (member.UserId, member.Role));
    }

    [Fact]
    public async Task A_workspace_is_not_created_when_its_owner_cannot_be()
    {
        var slug = $"orphan-{Guid.NewGuid():N}";
        var workspace = Workspace.Create("Orphan", slug, ownerId: Guid.NewGuid(), DateTimeOffset.UtcNow);
        await using (var db = Api.NewDbContext(workspace.Id))
        {
            db.Add(workspace);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
        }

        await using var check = Api.NewDbContext();
        Assert.False(await check.Workspaces.AnyAsync(w => w.Slug == slug, Ct));
    }

    [Fact]
    public async Task A_user_can_belong_to_several_workspaces_with_different_roles()
    {
        var (ada, bob) = (await NewAccountAsync(), await NewAccountAsync());
        var own = await CreateWorkspaceAsync(ada, "Same name");
        var other = await CreateWorkspaceAsync(bob, "Same name");
        await JoinAsync(bob, other.Id, ada, "Member");

        var mine = (await ada.Http.GetFromJsonAsync<List<WorkspaceDto>>("/api/workspaces", Json, Ct))!;

        Assert.Equal(2, mine.Count);
        Assert.NotEqual(own.Slug, other.Slug);
        Assert.Equal(WorkspaceRole.Owner, mine.Single(w => w.Id == own.Id).Role);
        Assert.Equal(WorkspaceRole.Member, mine.Single(w => w.Id == other.Id).Role);
    }

    [Fact]
    public async Task People_can_create_workspaces_with_the_same_name_at_the_same_time()
    {
        var accounts = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => NewAccountAsync()));
        var created = await Task.WhenAll(accounts.Select(a => CreateWorkspaceAsync(a, "Popular")));
        Assert.Equal(6, created.Select(w => w.Slug).Distinct().Count());
    }

    [Fact]
    public async Task Renaming_keeps_the_slug()
    {
        var ada = await NewAccountAsync();
        var workspace = await CreateWorkspaceAsync(ada);

        var response = await ada.Http.PutAsJsonAsync($"/api/workspaces/{workspace.Id}", new { name = "Renamed" }, Ct);

        var renamed = await response.Content.ReadFromJsonAsync<WorkspaceDto>(Json, Ct);
        Assert.Equal(workspace with { Name = "Renamed" }, renamed);
    }

    [Fact]
    public async Task A_blank_name_is_rejected()
    {
        var response = await (await NewAccountAsync()).Http.PostAsJsonAsync("/api/workspaces", new { name = " " }, Ct);
        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "validation_failed");
    }

    [Fact]
    public async Task Another_tenants_workspace_looks_exactly_like_a_missing_one()
    {
        var (a, b) = (await NewTeamAsync(), await NewTeamAsync());

        foreach (var id in new[] { b.Id, Guid.NewGuid() })
        {
            var url = $"/api/workspaces/{id}";
            HttpResponseMessage[] responses =
            [
                await a.Owner.Http.GetAsync(url, Ct),
                await a.Owner.Http.PutAsJsonAsync(url, new { name = "Hijacked" }, Ct),
                await a.Owner.Http.GetAsync($"{url}/members", Ct),
                await a.Owner.Http.DeleteAsync($"{url}/members/{b.Member.Id}", Ct),
                await a.Owner.Http.PutAsJsonAsync($"{url}/members/{b.Member.Id}/role", new { role = "Admin" }, Ct),
                await a.Owner.Http.PostAsJsonAsync($"{url}/transfer-ownership", new { userId = a.Owner.Id }, Ct),
                await a.Owner.Http.GetAsync($"{url}/invitations", Ct),
                await InviteRawAsync(a.Owner, id, a.Owner.Email, "Admin")
            ];
            foreach (var response in responses)
                await AssertProblemAsync(response, HttpStatusCode.NotFound, "workspace_not_found");
        }

        Assert.Equal(3, (await RolesAsync(b.Owner, b)).Count);
    }

    [Fact]
    public async Task Ids_from_another_tenant_do_not_work_inside_ones_own_workspace()
    {
        var (a, b) = (await NewTeamAsync(), await NewTeamAsync());
        var foreign = await InviteAsync(b.Owner, b.Id, ApiFixture.NewEmail());

        await AssertProblemAsync(await RemoveAsync(a.Owner, a, b.Member), HttpStatusCode.NotFound, "member_not_found");
        await AssertProblemAsync(
            await SetRoleAsync(a.Owner, a, b.Member, "Admin"), HttpStatusCode.NotFound, "member_not_found");
        await AssertProblemAsync(await TransferAsync(a.Owner, a, b.Member), HttpStatusCode.NotFound, "member_not_found");
        await AssertProblemAsync(
            await a.Owner.Http.DeleteAsync($"{a.Url}/invitations/{foreign.Invitation.Id}", Ct),
            HttpStatusCode.NotFound, "invitation_not_found");
    }

    [Fact]
    public async Task A_workspace_id_smuggled_in_elsewhere_is_ignored()
    {
        var (a, b) = (await NewTeamAsync(), await NewTeamAsync());
        var request = new HttpRequestMessage(HttpMethod.Put, $"{a.Url}?workspaceId={b.Id}")
        {
            Content = JsonContent.Create(new { name = "Only A", workspaceId = b.Id, id = b.Id })
        };
        request.Headers.Add("X-Workspace-Id", b.Id.ToString());

        Assert.Equal(HttpStatusCode.OK, (await a.Owner.Http.SendAsync(request, Ct)).StatusCode);

        Assert.Equal("Acme", (await b.Owner.Http.GetFromJsonAsync<WorkspaceDto>(b.Url, Json, Ct))!.Name);
    }

    [Fact]
    public void Every_workspace_endpoint_verifies_membership()
    {
        var endpoints = Api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.GetParameter(RequireWorkspaceRoleAttribute.RouteKey) is not null).ToList();

        Assert.NotEmpty(endpoints);
        Assert.All(endpoints, e =>
        {
            Assert.NotNull(e.Metadata.GetMetadata<RequireWorkspaceRoleAttribute>());
            Assert.Null(e.Metadata.GetMetadata<IAllowAnonymous>());
        });
    }
}

public sealed class MemberEndpointTests(ApiFixture api) : WorkspaceTestBase(api)
{
    [Fact]
    public async Task Members_can_read_but_not_manage()
    {
        var team = await NewTeamAsync();
        var member = team.Member;
        Assert.Equal(3, (await RolesAsync(member, team)).Count);

        HttpResponseMessage[] refused =
        [
            await member.Http.PutAsJsonAsync(team.Url, new { name = "Mine now" }, Ct),
            await member.Http.GetAsync($"{team.Url}/invitations", Ct),
            await InviteRawAsync(member, team.Id, ApiFixture.NewEmail(), "Member"),
            await SetRoleAsync(member, team, member, "Admin"),
            await RemoveAsync(member, team, team.Admin),
            await RemoveAsync(member, team, team.Owner),
            await TransferAsync(member, team, member)
        ];
        foreach (var response in refused)
            await AssertProblemAsync(response, HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Admins_manage_members_but_nothing_at_or_above_their_level()
    {
        var team = await NewTeamAsync();
        var second = await NewAccountAsync();
        await JoinAsync(team.Owner, team.Id, second, "Admin");
        var adminInvitation = await InviteAsync(team.Owner, team.Id, "future-admin@example.test", "Admin");

        HttpResponseMessage[] refused =
        [
            await team.Admin.Http.PutAsJsonAsync(team.Url, new { name = "Mine now" }, Ct),
            await SetRoleAsync(team.Admin, team, team.Member, "Admin"),
            await SetRoleAsync(team.Admin, team, team.Owner, "Member"),
            await RemoveAsync(team.Admin, team, team.Owner),
            await RemoveAsync(team.Admin, team, second),
            await TransferAsync(team.Admin, team, team.Admin),
            await InviteRawAsync(team.Admin, team.Id, ApiFixture.NewEmail(), "Admin"),
            await InviteRawAsync(team.Admin, team.Id, "future-admin@example.test", "Member"),
            await team.Admin.Http.DeleteAsync($"{team.Url}/invitations/{adminInvitation.Invitation.Id}", Ct)
        ];
        foreach (var response in refused)
            await AssertProblemAsync(response, HttpStatusCode.Forbidden, "forbidden");

        await InviteAsync(team.Admin, team.Id, ApiFixture.NewEmail());
        Assert.Equal(HttpStatusCode.NoContent, (await RemoveAsync(team.Admin, team, team.Member)).StatusCode);
    }

    [Fact]
    public async Task The_owner_cannot_leave_or_be_demoted()
    {
        var team = await NewTeamAsync();

        await AssertProblemAsync(await RemoveAsync(team.Owner, team, team.Owner), HttpStatusCode.Conflict, "owner_required");
        await AssertProblemAsync(
            await SetRoleAsync(team.Owner, team, team.Owner, "Member"), HttpStatusCode.Conflict, "owner_required");
        Assert.Equal(WorkspaceRole.Owner, (await RolesAsync(team.Owner, team))[team.Owner.Id]);
    }

    [Fact]
    public async Task The_database_refuses_a_second_owner()
    {
        var team = await NewTeamAsync();
        await using var db = Api.NewDbContext(team.Id);

        await Assert.ThrowsAnyAsync<Exception>(() => db.WorkspaceMembers.Where(m => m.UserId == team.Admin.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.Role, WorkspaceRole.Owner), Ct));
    }

    [Fact]
    public async Task Ownership_can_be_transferred_and_powers_move_with_it()
    {
        var team = await NewTeamAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await TransferAsync(team.Owner, team, team.Member)).StatusCode);

        var roles = await RolesAsync(team.Member, team);
        Assert.Equal(WorkspaceRole.Owner, roles[team.Member.Id]);
        Assert.Equal(WorkspaceRole.Admin, roles[team.Owner.Id]);
        await AssertProblemAsync(
            await TransferAsync(team.Owner, team, team.Owner), HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal(HttpStatusCode.NoContent, (await RemoveAsync(team.Owner, team, team.Owner)).StatusCode);
    }

    [Fact]
    public async Task Racing_transfers_and_removals_always_leave_exactly_one_owner()
    {
        for (var round = 0; round < 5; round++)
        {
            var team = await NewTeamAsync();

            await Task.WhenAll(
                TransferAsync(team.Owner, team, team.Admin),
                TransferAsync(team.Owner, team, team.Member),
                RemoveAsync(team.Owner, team, team.Admin),
                RemoveAsync(team.Owner, team, team.Member),
                SetRoleAsync(team.Owner, team, team.Member, "Admin"));

            await using var db = Api.NewDbContext(team.Id);
            Assert.Equal(1, await db.WorkspaceMembers.CountAsync(m => m.Role == WorkspaceRole.Owner, Ct));
        }
    }

    [Fact]
    public async Task Role_changes_apply_to_the_next_request_with_the_same_token()
    {
        var team = await NewTeamAsync();
        var invitations = $"{team.Url}/invitations";
        Assert.Equal(HttpStatusCode.Forbidden, (await team.Member.Http.GetAsync(invitations, Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await SetRoleAsync(team.Owner, team, team.Member, "Admin")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await team.Member.Http.GetAsync(invitations, Ct)).StatusCode);

        await SetRoleAsync(team.Owner, team, team.Member, "Member");
        Assert.Equal(HttpStatusCode.Forbidden, (await team.Member.Http.GetAsync(invitations, Ct)).StatusCode);
    }

    [Fact]
    public async Task Removed_members_lose_access_immediately()
    {
        var team = await NewTeamAsync();
        Assert.Equal(HttpStatusCode.OK, (await team.Member.Http.GetAsync(team.Url, Ct)).StatusCode);

        await RemoveAsync(team.Owner, team, team.Member);

        await AssertProblemAsync(
            await team.Member.Http.GetAsync(team.Url, Ct), HttpStatusCode.NotFound, "workspace_not_found");
        Assert.Empty((await team.Member.Http.GetFromJsonAsync<List<WorkspaceDto>>("/api/workspaces", Json, Ct))!);
    }

    [Fact]
    public async Task A_member_can_leave()
    {
        var team = await NewTeamAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await RemoveAsync(team.Member, team, team.Member)).StatusCode);
        Assert.DoesNotContain(team.Member.Id, (await RolesAsync(team.Owner, team)).Keys);
    }

    [Theory]
    [InlineData("Owner")]
    [InlineData("Superuser")]
    [InlineData(2)]
    [InlineData(null)]
    public async Task Invalid_roles_are_rejected(object? role)
    {
        var team = await NewTeamAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await SetRoleAsync(team.Owner, team, team.Member, role)).StatusCode);
        Assert.Equal(WorkspaceRole.Member, (await RolesAsync(team.Owner, team))[team.Member.Id]);
    }
}

public sealed class InvitationEndpointTests(ApiFixture api) : WorkspaceTestBase(api)
{
    [Fact]
    public async Task An_invitation_can_be_previewed_without_an_account_and_accepted_once()
    {
        var (owner, guest) = (await NewAccountAsync(), await NewAccountAsync());
        var workspace = await CreateWorkspaceAsync(owner);
        var (invitation, token) = await InviteAsync(owner, workspace.Id, guest.Email.ToUpperInvariant(), "Admin");

        var preview = await Api.NewClient().PostAsJsonAsync("/api/invitations/preview", new { token }, Ct);
        Assert.Equal(new InvitationPreviewDto("Acme", guest.Email, WorkspaceRole.Admin, "Test User"),
            await preview.Content.ReadFromJsonAsync<InvitationPreviewDto>(Json, Ct));

        var accepted = await AcceptAsync(guest, token);
        Assert.Equal(workspace with { Role = WorkspaceRole.Admin },
            await accepted.Content.ReadFromJsonAsync<WorkspaceDto>(Json, Ct));
        await AssertProblemAsync(await AcceptAsync(guest, token), HttpStatusCode.Gone, "invitation_used");
        Assert.Equal(InvitationStatus.Accepted, (await ListAsync(owner, workspace.Id)).Single(i => i.Id == invitation.Id).Status);
    }

    [Fact]
    public async Task A_used_invitation_does_not_readmit_someone_who_was_removed()
    {
        var (owner, guest) = (await NewAccountAsync(), await NewAccountAsync());
        var id = (await CreateWorkspaceAsync(owner)).Id;
        var token = (await InviteAsync(owner, id, guest.Email)).Token;
        await AcceptAsync(guest, token);
        await owner.Http.DeleteAsync($"/api/workspaces/{id}/members/{guest.Id}", Ct);

        await AssertProblemAsync(await AcceptAsync(guest, token), HttpStatusCode.Gone, "invitation_used");
    }

    [Fact]
    public async Task Simultaneous_acceptance_succeeds_once()
    {
        var (owner, guest) = (await NewAccountAsync(), await NewAccountAsync());
        var id = (await CreateWorkspaceAsync(owner)).Id;
        var token = (await InviteAsync(owner, id, guest.Email)).Token;

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => AcceptAsync(guest, token)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(responses, r => Assert.True(
            r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict or HttpStatusCode.Gone, $"{r.StatusCode}"));
    }

    [Fact]
    public async Task An_expired_invitation_is_refused()
    {
        var (owner, guest) = (await NewAccountAsync(), await NewAccountAsync());
        var id = (await CreateWorkspaceAsync(owner)).Id;
        var (invitation, token) = await InviteAsync(owner, id, guest.Email);
        await using (var db = Api.NewDbContext(id))
        {
            await db.WorkspaceInvitations.Where(i => i.Id == invitation.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.ExpiresAt, DateTimeOffset.UtcNow.AddSeconds(-1)), Ct);
        }

        await AssertProblemAsync(await AcceptAsync(guest, token), HttpStatusCode.Gone, "invitation_expired");
        Assert.Equal(InvitationStatus.Expired, Assert.Single(await ListAsync(owner, id)).Status);
        await InviteAsync(owner, id, guest.Email); // An expired one does not block a new invitation.
    }

    [Fact]
    public async Task A_revoked_or_replaced_invitation_is_refused()
    {
        var (owner, guest) = (await NewAccountAsync(), await NewAccountAsync());
        var id = (await CreateWorkspaceAsync(owner)).Id;

        var first = await InviteAsync(owner, id, guest.Email);
        var second = await InviteAsync(owner, id, guest.Email);
        await AssertProblemAsync(await AcceptAsync(guest, first.Token), HttpStatusCode.Gone, "invitation_revoked");

        var revoke = await owner.Http.DeleteAsync($"/api/workspaces/{id}/invitations/{second.Invitation.Id}", Ct);
        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        await AssertProblemAsync(await AcceptAsync(guest, second.Token), HttpStatusCode.Gone, "invitation_revoked");
    }

    [Fact]
    public async Task An_invitation_is_useless_to_anyone_but_its_recipient()
    {
        var (owner, thief) = (await NewAccountAsync(), await NewAccountAsync());
        var id = (await CreateWorkspaceAsync(owner)).Id;
        var token = (await InviteAsync(owner, id, ApiFixture.NewEmail())).Token;

        await AssertProblemAsync(
            await AcceptAsync(thief, token), HttpStatusCode.Forbidden, "invitation_email_mismatch");
        await AssertProblemAsync(
            await AcceptAsync(thief, "made-up-token"), HttpStatusCode.NotFound, "invitation_not_found");
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Api.NewClient().PostAsJsonAsync("/api/invitations/accept", new { token }, Ct)).StatusCode);
    }

    [Fact]
    public async Task Invitations_stop_working_when_the_inviter_loses_the_right_to_invite()
    {
        var team = await NewTeamAsync();
        var (first, second) = (await NewAccountAsync(), await NewAccountAsync());
        var beforeDemotion = await InviteAsync(team.Admin, team.Id, first.Email);
        await SetRoleAsync(team.Owner, team, team.Admin, "Member");
        await AssertProblemAsync(
            await AcceptAsync(first, beforeDemotion.Token), HttpStatusCode.Gone, "invitation_revoked");

        await SetRoleAsync(team.Owner, team, team.Admin, "Admin");
        var beforeRemoval = await InviteAsync(team.Admin, team.Id, second.Email);
        await RemoveAsync(team.Owner, team, team.Admin);
        await AssertProblemAsync(
            await AcceptAsync(second, beforeRemoval.Token), HttpStatusCode.Gone, "invitation_revoked");
    }

    [Fact]
    public async Task Existing_members_cannot_be_invited()
    {
        var team = await NewTeamAsync();
        await AssertProblemAsync(await InviteRawAsync(team.Owner, team.Id, team.Member.Email, "Admin"),
            HttpStatusCode.Conflict, "already_member");
    }

    [Theory]
    [InlineData("not-an-email", "Member")]
    [InlineData("guest@example.test", "Owner")]
    [InlineData("guest@example.test", null)]
    public async Task Invalid_invitations_are_rejected(string email, string? role)
    {
        var owner = await NewAccountAsync();
        var id = (await CreateWorkspaceAsync(owner)).Id;
        await AssertProblemAsync(
            await InviteRawAsync(owner, id, email, role!), HttpStatusCode.BadRequest, "validation_failed");
    }

    [Fact]
    public async Task Only_a_hash_of_the_token_is_stored_and_lists_never_show_it()
    {
        var owner = await NewAccountAsync();
        var id = (await CreateWorkspaceAsync(owner)).Id;
        var token = (await InviteAsync(owner, id, ApiFixture.NewEmail())).Token;

        await using var db = Api.NewDbContext(id);
        var stored = await db.WorkspaceInvitations.SingleAsync(Ct);
        Assert.NotEqual(token, stored.TokenHash);
        var list = await owner.Http.GetStringAsync($"/api/workspaces/{id}/invitations", Ct);
        Assert.DoesNotContain(token, list);
        Assert.DoesNotContain(stored.TokenHash, list);
    }

    private static async Task<List<InvitationDto>> ListAsync(Account who, Guid workspaceId) =>
        (await who.Http.GetFromJsonAsync<List<InvitationDto>>($"/api/workspaces/{workspaceId}/invitations", Json, Ct))!;
}
