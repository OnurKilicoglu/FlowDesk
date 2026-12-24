using FlowDesk.Application.Projects;
using FlowDesk.Domain.Common;
using FlowDesk.Domain.Customers;
using FlowDesk.Domain.Projects;
using FlowDesk.Domain.Tasks;
using static FlowDesk.Domain.Workspaces.WorkspaceRole;

namespace FlowDesk.UnitTests;

public sealed class WorkTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Project_rights_follow_workspace_role_and_part_in_the_project()
    {
        Assert.True(ProjectPolicy.CanAdminister(Admin));
        Assert.False(ProjectPolicy.CanAdminister(Member));
        Assert.True(ProjectPolicy.CanManage(Member, isLead: true));
        Assert.False(ProjectPolicy.CanManage(Member, isLead: false));
        Assert.True(ProjectPolicy.CanContribute(Owner, isOnTeam: false));
        Assert.True(ProjectPolicy.CanContribute(Member, isOnTeam: true));
        Assert.False(ProjectPolicy.CanContribute(Member, isOnTeam: false));

        Assert.True(ProjectPolicy.CanManageTasks(Owner, isLead: false));
        Assert.True(ProjectPolicy.CanManageTasks(Admin, isLead: false));
        Assert.True(ProjectPolicy.CanManageTasks(Member, isLead: true));
        Assert.False(ProjectPolicy.CanManageTasks(Member, isLead: false));

        Assert.True(ProjectPolicy.CanMoveTask(Admin, isLead: false, isOnTeam: false, isAssignee: false));
        Assert.True(ProjectPolicy.CanMoveTask(Member, isLead: true, isOnTeam: true, isAssignee: false));
        Assert.True(ProjectPolicy.CanMoveTask(Member, isLead: false, isOnTeam: true, isAssignee: true));
        Assert.False(ProjectPolicy.CanMoveTask(Member, isLead: false, isOnTeam: true, isAssignee: false));
        Assert.False(ProjectPolicy.CanMoveTask(Member, isLead: false, isOnTeam: false, isAssignee: true));
    }

    [Fact]
    public void Sort_keys_fall_between_their_neighbours_until_the_gap_is_used_up()
    {
        Assert.Equal(TaskOrdering.Step, TaskOrdering.Between(null, null));
        Assert.True(TaskOrdering.Between(null, 5) < 5);
        Assert.True(TaskOrdering.Between(5, null) > 5);
        Assert.Null(TaskOrdering.Between(5, 5));

        decimal low = 0, high = TaskOrdering.Step;
        var moves = 0;
        while (TaskOrdering.Between(low, high) is { } middle)
        {
            Assert.InRange(middle, low, high);
            high = middle;
            moves++;
        }

        Assert.InRange(moves, 25, 100);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(3, 1, 33)]
    [InlineData(200, 199, 99)]
    [InlineData(4, 4, 100)]
    public void Progress_is_the_share_of_done_tasks_and_100_only_when_all_are(int total, int done, int expected) =>
        Assert.Equal(expected, new TaskStats(total, total - done, 0, 0, done, 0).Progress);

    [Fact]
    public void Labels_are_trimmed_deduplicated_and_limited()
    {
        var task = NewTask();
        task.Update(Details(labels: [" Api ", "api", "ui"]), Now);
        Assert.Equal(["Api", "ui"], task.Labels);

        Assert.Throws<DomainException>(
            () => task.Update(Details(labels: [.. Enumerable.Range(0, 9).Select(i => $"l{i}")]), Now));
    }

    [Fact]
    public void A_task_cannot_be_due_before_it_starts() =>
        Assert.Throws<DomainException>(() => NewTask().Update(
            Details(start: new DateOnly(2026, 2, 2), due: new DateOnly(2026, 2, 1)), Now));

    [Fact]
    public void Blank_customer_details_become_null()
    {
        var customer = new Customer(Guid.NewGuid(), "Acme", CustomerStatus.Lead, Now);
        customer.Update(new CustomerDetails(" Acme ", " ", "", null, "Retail ", null, null, CustomerStatus.Active), Now);

        Assert.Equal(("Acme", null, null, "Retail"),
            (customer.CompanyName, customer.ContactName, customer.Email, customer.Industry));
    }

    private static TaskItem NewTask() =>
        new(Guid.NewGuid(), Guid.NewGuid(), "Task", Guid.NewGuid(), null, Priority.Low, null, Now);

    private static TaskDetails Details(string[]? labels = null, DateOnly? start = null, DateOnly? due = null) =>
        new("Task", null, null, Priority.Low, start, due, labels ?? []);
}
