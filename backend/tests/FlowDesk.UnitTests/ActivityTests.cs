using FlowDesk.Application.Activity;
using FlowDesk.Application.Dashboard;
using FlowDesk.Domain.Auditing;
using FlowDesk.Domain.Workspaces;

namespace FlowDesk.UnitTests;

public sealed class ActivityTests
{
    [Fact]
    public void Only_real_changes_are_listed_and_hidden_ones_carry_no_values()
    {
        var changes = new ChangeSet()
            .Add("Status", WorkspaceRole.Member, WorkspaceRole.Admin)
            .Add("DueDate", null, (DateOnly?)new DateOnly(2026, 3, 1))
            .Add("Name", "same", "same")
            .AddHidden("Phone", "+90 1", "+90 2")
            .AddHidden("Email", "a@example.test", "a@example.test");

        Assert.Equal(
            [new("Status", "Member", "Admin"), new("DueDate", null, "2026-03-01"), new FieldChange("Phone")], changes.Items);
    }

    [Fact]
    public void Members_do_not_see_entries_about_people_and_the_workspace()
    {
        Assert.Equal([AuditSubject.Customer, AuditSubject.Project, AuditSubject.Task], AuditPolicy.VisibleTo(WorkspaceRole.Member));
        Assert.Equal(Enum.GetValues<AuditSubject>(), AuditPolicy.VisibleTo(WorkspaceRole.Admin));
        Assert.Equal(Enum.GetValues<AuditSubject>(), AuditPolicy.VisibleTo(WorkspaceRole.Owner));
    }

    [Theory]
    [InlineData(30, "Europe/Istanbul", true)]
    [InlineData(7, "UTC", true)]
    [InlineData(90, "America/Argentina/Buenos_Aires", true)]
    [InlineData(31, "UTC", false)]
    [InlineData(30, "", false)]
    [InlineData(30, "UTC'; DROP TABLE tasks", false)]
    public void Dashboard_input_is_validated(int days, string timeZone, bool valid) =>
        Assert.Equal(valid, new DashboardQueryValidator()
            .Validate(new DashboardQuery { Days = days, TimeZone = timeZone }).IsValid);
}
