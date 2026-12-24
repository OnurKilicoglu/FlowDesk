using FlowDesk.Application.Common;
using FlowDesk.Domain.Common;
using FlowDesk.Domain.Customers;
using FlowDesk.Domain.Projects;
using FlowDesk.Domain.Tasks;
using FlowDesk.Domain.Users;
using FlowDesk.Domain.Workspaces;
using FlowDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FlowDesk.IntegrationTests;

/// <summary>Isolation guarantees of the persistence layer, below any endpoint.</summary>
public sealed class TenantDataTests(ApiFixture api)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Tenant(Guid WorkspaceId, Guid OwnerId, Guid CustomerId);

    private async Task<Tenant> SeedAsync(string customerName = "Northwind Demo")
    {
        var user = User.Register(ApiFixture.NewEmail(), "Owner", Now);
        user.SetPasswordHash("unused");
        var workspace = Workspace.Create("Workspace", $"ws-{Guid.NewGuid():N}", user.Id, Now);
        var customer = new Customer(workspace.Id, customerName, CustomerStatus.Active, Now);

        await using var db = api.NewDbContext(workspace.Id);
        db.AddRange(user, workspace, customer);
        await db.SaveChangesAsync(Ct);
        return new Tenant(workspace.Id, user.Id, customer.Id);
    }

    [Fact]
    public async Task Queries_return_only_the_current_tenants_rows()
    {
        var (a, b) = (await SeedAsync(), await SeedAsync());

        await using var db = api.NewDbContext(a.WorkspaceId);

        Assert.Equal(a.CustomerId, Assert.Single(await db.Customers.ToListAsync(Ct)).Id);
        Assert.Null(await db.Customers.FirstOrDefaultAsync(c => c.Id == b.CustomerId, Ct));
        Assert.Null(await db.Customers.FindAsync([b.CustomerId], Ct));
    }

    [Fact]
    public async Task Without_a_resolved_tenant_nothing_is_visible()
    {
        await SeedAsync();

        await using var db = api.NewDbContext();

        Assert.Empty(await db.Customers.ToListAsync(Ct));
        Assert.Empty(await db.WorkspaceMembers.ToListAsync(Ct));
    }

    [Fact]
    public async Task Bulk_deletes_cannot_reach_another_tenant()
    {
        var (a, b) = (await SeedAsync(), await SeedAsync());

        await using var db = api.NewDbContext(a.WorkspaceId);

        Assert.Equal(0, await db.Customers.Where(c => c.Id == b.CustomerId).ExecuteDeleteAsync(Ct));
    }

    [Fact]
    public async Task Writes_to_another_tenant_are_blocked()
    {
        var (a, b) = (await SeedAsync(), await SeedAsync());
        await using var db = api.NewDbContext(a.WorkspaceId);

        db.Add(new Customer(b.WorkspaceId, "Intruder", CustomerStatus.Lead, Now));

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task The_database_itself_rejects_references_across_tenants()
    {
        var (a, b) = (await SeedAsync(), await SeedAsync());
        await using var db = api.NewDbContext(a.WorkspaceId);

        db.Add(new Project(a.WorkspaceId, "Leaky", a.OwnerId, b.CustomerId, null, null, Priority.Low, Now));

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation,
            Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Fact]
    public async Task Names_are_unique_per_tenant_not_globally()
    {
        var a = await SeedAsync("Same Name");
        await SeedAsync("Same Name");

        await using var db = api.NewDbContext(a.WorkspaceId);
        db.Add(new Customer(a.WorkspaceId, "Same Name", CustomerStatus.Lead, Now));

        await Assert.ThrowsAsync<ConflictException>(() => db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Deleting_projects_then_the_workspace_removes_all_of_its_data()
    {
        var tenant = await SeedAsync();
        await using var db = api.NewDbContext(tenant.WorkspaceId);
        var project = new Project(
            tenant.WorkspaceId, "Site", tenant.OwnerId, tenant.CustomerId, null, null, Priority.High, Now);
        db.AddRange(project, new ProjectMember(tenant.WorkspaceId, project.Id, tenant.OwnerId, Now),
            new TaskItem(tenant.WorkspaceId, project.Id, "Draft", tenant.OwnerId, tenant.OwnerId, Priority.Low, null, Now));
        await db.SaveChangesAsync(Ct);

        await db.Projects.ExecuteDeleteAsync(Ct);
        await db.Workspaces.Where(w => w.Id == tenant.WorkspaceId).ExecuteDeleteAsync(Ct);

        Assert.False(await db.Tasks.AnyAsync(Ct));
        Assert.False(await db.Projects.AnyAsync(Ct));
        Assert.False(await db.Customers.AnyAsync(Ct));
        Assert.True(await db.Users.AnyAsync(u => u.Id == tenant.OwnerId, Ct));
    }

    [Fact]
    public void Every_tenant_entity_has_the_filter_and_no_migration_is_missing()
    {
        using var db = api.NewDbContext();

        Assert.All(
            db.Model.GetEntityTypes().Where(t => typeof(ITenantOwned).IsAssignableFrom(t.ClrType)),
            t => Assert.NotNull(t.FindDeclaredQueryFilter(AppDbContext.TenantFilter)));
        Assert.False(db.Database.HasPendingModelChanges());
    }
}
