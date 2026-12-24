using FlowDesk.Application.Workspaces;
using FlowDesk.Domain.Common;
using FlowDesk.Domain.Workspaces;
using FlowDesk.Infrastructure.Auth;
using Microsoft.Extensions.Time.Testing;
using static FlowDesk.Domain.Workspaces.WorkspaceRole;

namespace FlowDesk.UnitTests;

public sealed class WorkspaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 9, 0, 0, TimeSpan.Zero);

    // The full matrix: anything not listed as allowed must be refused.
    [Fact]
    public void Managing_people_requires_admin_and_a_higher_role()
    {
        (WorkspaceRole, WorkspaceRole)[] allowed = [(Owner, Admin), (Owner, Member), (Admin, Member)];
        foreach (var actor in Enum.GetValues<WorkspaceRole>())
            foreach (var other in Enum.GetValues<WorkspaceRole>())
            {
                Assert.Equal(allowed.Contains((actor, other)), WorkspacePolicy.CanInvite(actor, other));
                Assert.Equal(allowed.Contains((actor, other)), WorkspacePolicy.CanRemove(actor, other));
            }
    }

    [Fact]
    public void Only_the_owner_changes_roles_and_never_the_owner_role()
    {
        foreach (var actor in Enum.GetValues<WorkspaceRole>())
            foreach (var from in Enum.GetValues<WorkspaceRole>())
                foreach (var to in Enum.GetValues<WorkspaceRole>())
                    Assert.Equal(actor == Owner && from != Owner && to != Owner, WorkspacePolicy.CanChangeRole(actor, from, to));
    }

    [Fact]
    public void The_owner_role_cannot_be_assigned_or_dropped_as_a_role_change()
    {
        var owner = new WorkspaceMember(Guid.NewGuid(), Guid.NewGuid(), Owner, Now);
        var member = new WorkspaceMember(Guid.NewGuid(), Guid.NewGuid(), Member, Now);

        Assert.Throws<DomainException>(() => owner.ChangeRole(Admin));
        Assert.Throws<DomainException>(() => member.ChangeRole(Owner));
        Assert.Throws<DomainException>(member.StepDownAsOwner);
    }

    [Fact]
    public void An_invitation_can_be_accepted_once_and_only_in_time()
    {
        var used = NewInvitation();
        Assert.Equal(Member, used.Accept(Guid.NewGuid(), Now).Role);
        var revoked = NewInvitation();
        revoked.Revoke(Now);

        Assert.Throws<DomainException>(() => used.Accept(Guid.NewGuid(), Now));
        Assert.Throws<DomainException>(() => used.Revoke(Now));
        Assert.Throws<DomainException>(() => revoked.Accept(Guid.NewGuid(), Now));
        Assert.Throws<DomainException>(
            () => NewInvitation().Accept(Guid.NewGuid(), Now + WorkspaceInvitation.Lifetime));
    }

    [Fact]
    public void Nobody_can_be_invited_as_owner() =>
        Assert.Throws<DomainException>(
            () => new WorkspaceInvitation(Guid.NewGuid(), "a@example.test", Owner, "hash", Guid.NewGuid(), Now));

    [Theory]
    [InlineData("Acme Studio", "acme-studio")]
    [InlineData("  İstanbul Çözüm & Işık A.Ş. ", "istanbul-cozum-isik-a-s")]
    [InlineData("日本", "workspace")]
    public void Slugs_are_readable(string name, string slug) => Assert.Equal(slug, WorkspaceSlug.From(name));

    [Fact]
    public void Every_generated_slug_is_accepted_by_the_domain()
    {
        foreach (var name in new[] { new string('x', 100), "a - b", "--", "Ünal/Örnek", new string('é', 100) })
            Workspace.Create("Name", WorkspaceSlug.NewFor(name), Guid.NewGuid(), Now);
    }

    [Fact]
    public void The_fallback_counter_limits_and_then_forgets()
    {
        var clock = new FakeTimeProvider(Now);
        using var counter = new InMemoryLoginCounter(clock);
        var window = TimeSpan.FromMinutes(15);

        Assert.Null(counter.Register("a", 2, window));
        Assert.Null(counter.Register("a", 2, window));
        Assert.Equal(window, counter.Register("a", 2, window));
        Assert.Null(counter.Register("b", 2, window));

        clock.Advance(window);
        Assert.Null(counter.Register("a", 2, window));
        counter.Register("a", 1, window);
        counter.Reset("a");
        Assert.Null(counter.Register("a", 1, window));
    }

    private static WorkspaceInvitation NewInvitation() =>
        new(Guid.NewGuid(), "Guest@Example.test", Member, "hash", Guid.NewGuid(), Now);
}
