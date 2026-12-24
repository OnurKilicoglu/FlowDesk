using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using FlowDesk.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace FlowDesk.IntegrationTests;

/// <summary>Guarantees that hold for the API as a whole rather than for one feature.</summary>
public sealed partial class HardeningTests(ApiFixture api) : WorkTestBase(api)
{
    [Fact]
    public async Task Everything_except_a_short_list_requires_authentication()
    {
        var endpoints = Api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();
        string Name(RouteEndpoint e) => "/" + e.RoutePattern.RawText!.TrimStart('/');

        Assert.Equal(
            ["/api/auth/login", "/api/auth/logout", "/api/auth/refresh", "/api/auth/register", "/api/invitations/preview",
                "/health/live", "/health/ready"],
            endpoints.Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null).Select(Name).Distinct().Order());

        var anonymous = Api.NewClient();
        foreach (var endpoint in endpoints.Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is null))
        {
            var path = RouteParameter().Replace(Name(endpoint), Guid.NewGuid().ToString());
            foreach (var method in endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["GET"])
            {
                var response = await anonymous.SendAsync(new HttpRequestMessage(new HttpMethod(method), path)
                {
                    Content = method == "GET" ? null : JsonContent.Create(new { })
                }, Ct);
                Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{method} {path}: {response.StatusCode}");
            }
        }
    }

    [Fact]
    public async Task Characters_the_database_cannot_store_are_bad_input()
    {
        var team = await NewTeamAsync();
        await AssertProblemAsync(await team.Owner.Http.PostAsJsonAsync($"{team.Url}/customers", CustomerBody("a\0b"), Ct),
            HttpStatusCode.BadRequest, "invalid_text");
        await AssertProblemAsync(await team.Owner.Http.GetAsync($"{team.Url}/customers?search=%00", Ct),
            HttpStatusCode.BadRequest, "invalid_text");
    }

    [Fact]
    public async Task Hostile_text_is_data_not_code()
    {
        var team = await NewTeamAsync();
        const string name = "'; DROP TABLE customers; -- <script>alert(1)</script>";
        await NewCustomerAsync(team, name);

        var found = await GetAsync<PagedResult<Application.Customers.CustomerListItem>>(
            team.Member, $"{team.Url}/customers?search={Uri.EscapeDataString("'; DROP TABLE")}");
        Assert.Equal(name, Assert.Single(found.Items).CompanyName);
        Assert.Empty((await GetAsync<PagedResult<Application.Customers.CustomerListItem>>(
            team.Member, $"{team.Url}/customers?search={Uri.EscapeDataString("' OR 1=1 --")}")).Items);
    }

    [Fact]
    public async Task The_number_of_queries_does_not_grow_with_the_data()
    {
        var team = await NewTeamAsync();
        var project = await NewProjectAsync(team, team.Owner, team.Member);
        async Task AddAsync(int count)
        {
            for (var i = 0; i < count; i++)
            {
                await NewCustomerAsync(team, $"Customer {Guid.NewGuid():N}");
                await NewProjectAsync(team, team.Owner, team.Member);
                var task = await NewTaskAsync(team, project.Id, "Task", team.Member, due: Today);
                await team.Owner.Http.PostAsJsonAsync($"{team.Url}/tasks/{task.Id}/comments", new { body = "Hi" }, Ct);
            }
        }

        await AddAsync(1);
        var task = await NewTaskAsync(team, project.Id, "Commented");
        string[] urls =
        [
            $"{team.Url}/customers", $"{team.Url}/projects", $"{team.Url}/projects/{project.Id}", $"{team.Url}/projects/{project.Id}/tasks",
            $"{team.Url}/tasks/{task.Id}", $"{team.Url}/my-tasks", $"{team.Url}/members", $"{team.Url}/dashboard", $"{team.Url}/activity",
            "/api/me/notifications", "/api/workspaces"
        ];
        var before = new List<int>();
        foreach (var url in urls)
            before.Add(await CountQueriesAsync(team.Member, url));

        await AddAsync(4);
        for (var i = 0; i < urls.Length; i++)
        {
            var after = await CountQueriesAsync(team.Member, urls[i]);
            TestContext.Current.TestOutputHelper!.WriteLine($"{urls[i].Replace(team.Url, "")}: {after} queries");
            Assert.True(before[i] == after && after is > 0 and <= 12, $"{urls[i]}: {before[i]} queries, then {after}");
        }
    }

    /// <summary>Counts the commands of one request by its trace id, so tests running in parallel do not interfere.</summary>
    private static async Task<int> CountQueriesAsync(Account who, string url)
    {
        var trace = ActivityTraceId.CreateRandom();
        var count = 0;
        using var _ = DiagnosticListener.AllListeners.Subscribe(new Observer<DiagnosticListener>(listener =>
        {
            if (listener.Name == DbLoggerCategory.Name)
                listener.Subscribe(new Observer<KeyValuePair<string, object?>>(e =>
                {
                    if (e.Key == RelationalEventId.CommandExecuted.Name && System.Diagnostics.Activity.Current?.TraceId == trace)
                        Interlocked.Increment(ref count);
                }));
        }));
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("traceparent", $"00-{trace}-{ActivitySpanId.CreateRandom()}-01");
        (await who.Http.SendAsync(request, Ct)).EnsureSuccessStatusCode();
        return count;
    }

    private sealed class Observer<T>(Action<T> onNext) : IObserver<T>
    {
        public void OnNext(T value) => onNext(value);
        public void OnError(Exception error) { }
        public void OnCompleted() { }
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex RouteParameter();
}
