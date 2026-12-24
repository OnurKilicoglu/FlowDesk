using FlowDesk.Domain.Common;
using FlowDesk.Domain.Customers;
using FlowDesk.Domain.Workspaces;

namespace FlowDesk.Domain.Projects;

public enum ProjectStatus
{
    Planned,
    Active,
    OnHold,
    Completed,
    Cancelled
}

public sealed record ProjectDetails(
    string Name, string? Description, Guid? CustomerId, Guid OwnerId,
    DateOnly? StartDate, DateOnly? DueDate, Priority Priority, ProjectStatus Status);

public sealed class Project : Entity, ITenantOwned
{
    public const int NameMaxLength = 160;
    public const int DescriptionMaxLength = 4000;

    private Project() { }

    public Project(
        Guid workspaceId, string name, Guid ownerId, Guid? customerId,
        DateOnly? startDate, DateOnly? dueDate, Priority priority, DateTimeOffset now)
    {
        WorkspaceId = workspaceId;
        CreatedAt = now;
        Update(new ProjectDetails(
            name, null, customerId, ownerId, startDate, dueDate, priority, ProjectStatus.Planned), now);
    }

    public void Update(ProjectDetails details, DateTimeOffset now)
    {
        if (details.StartDate > details.DueDate)
            throw new DomainException("Due date cannot be earlier than start date.");

        Name = Guard.Required(details.Name, NameMaxLength, "Project name");
        Description = Guard.Optional(details.Description, DescriptionMaxLength, "Description");
        CustomerId = details.CustomerId;
        OwnerId = details.OwnerId;
        StartDate = details.StartDate;
        DueDate = details.DueDate;
        Priority = details.Priority;
        Status = details.Status;
        UpdatedAt = now;
    }

    public Guid WorkspaceId { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    /// <summary>The person responsible, shown as the project lead. Always on the team.</summary>
    public Guid OwnerId { get; private set; }
    public WorkspaceMember Owner { get; private set; } = null!;
    public Guid? CustomerId { get; private set; }
    public Customer? Customer { get; private set; }
    public ProjectStatus Status { get; private set; }
    public Priority Priority { get; private set; }
    public DateOnly? StartDate { get; private set; }
    public DateOnly? DueDate { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public IReadOnlyCollection<ProjectMember> Team { get; private set; } = new List<ProjectMember>();
}

public sealed class ProjectMember : ITenantOwned
{
    private ProjectMember() { }

    public ProjectMember(Guid workspaceId, Guid projectId, Guid userId, DateTimeOffset addedAt)
    {
        WorkspaceId = workspaceId;
        ProjectId = projectId;
        UserId = userId;
        AddedAt = addedAt;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid ProjectId { get; private set; }
    public Project Project { get; private set; } = null!;
    public Guid UserId { get; private set; }
    public WorkspaceMember Member { get; private set; } = null!;
    public DateTimeOffset AddedAt { get; private set; }
}
