using FlowDesk.Domain.Common;
using FlowDesk.Domain.Projects;
using FlowDesk.Domain.Tasks;
using FlowDesk.Domain.Users;
using FlowDesk.Domain.Workspaces;

namespace FlowDesk.UnitTests;

public sealed class DomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Registering_normalizes_email_and_name()
    {
        var user = User.Register("  Ada@Example.COM ", " Ada Demo ", Now);

        Assert.Equal("ada@example.com", user.Email);
        Assert.Equal("Ada Demo", user.FullName);
    }

    [Fact]
    public void Rotation_consumes_the_token_and_keeps_family_and_expiry()
    {
        var token = RefreshToken.StartFamily(Guid.NewGuid(), "hash-1", Now, TimeSpan.FromDays(14));

        var next = token.Rotate("hash-2", Now.AddDays(3));

        Assert.False(token.IsUsable(Now.AddDays(3)));
        Assert.True(next.IsUsable(Now.AddDays(3)));
        Assert.Equal(token.FamilyId, next.FamilyId);
        Assert.Equal(token.ExpiresAt, next.ExpiresAt);
    }

    [Fact]
    public void Consumed_revoked_and_expired_tokens_cannot_rotate()
    {
        var consumed = RefreshToken.StartFamily(Guid.NewGuid(), "a", Now, TimeSpan.FromDays(1));
        consumed.Rotate("b", Now);
        var revoked = RefreshToken.StartFamily(Guid.NewGuid(), "c", Now, TimeSpan.FromDays(1));
        revoked.Revoke(Now);
        var expired = RefreshToken.StartFamily(Guid.NewGuid(), "d", Now, TimeSpan.FromDays(1));

        Assert.Throws<DomainException>(() => consumed.Rotate("x", Now));
        Assert.Throws<DomainException>(() => revoked.Rotate("x", Now));
        Assert.Throws<DomainException>(() => expired.Rotate("x", Now.AddDays(1)));
    }

    [Fact]
    public void A_new_workspace_has_its_creator_as_owner()
    {
        var ownerId = Guid.NewGuid();

        var member = Assert.Single(Workspace.Create("Acme", "acme", ownerId, Now).Members);

        Assert.Equal((ownerId, WorkspaceRole.Owner), (member.UserId, member.Role));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Acme")]
    [InlineData("-acme")]
    [InlineData("acme--co")]
    [InlineData("acme/co")]
    public void Invalid_slugs_are_rejected(string slug) =>
        Assert.Throws<DomainException>(() => Workspace.Create("Acme", slug, Guid.NewGuid(), Now));

    [Fact]
    public void Project_cannot_end_before_it_starts() =>
        Assert.Throws<DomainException>(() => new Project(
            Guid.NewGuid(), "Site", Guid.NewGuid(), null,
            new DateOnly(2026, 2, 1), new DateOnly(2026, 1, 31), Priority.Medium, Now));

    [Fact]
    public void Completion_time_is_set_once_and_cleared_on_reopen()
    {
        var task = new TaskItem(
            Guid.NewGuid(), Guid.NewGuid(), "Draft", Guid.NewGuid(), null, Priority.Low, null, Now);

        task.MoveTo(TaskItemStatus.Done, 1, Now);
        task.MoveTo(TaskItemStatus.Done, 2, Now.AddHours(1));
        Assert.Equal(Now, task.CompletedAt);

        task.MoveTo(TaskItemStatus.Review, 1, Now.AddHours(2));
        Assert.Null(task.CompletedAt);
    }
}
