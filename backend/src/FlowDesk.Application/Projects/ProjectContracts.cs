using FlowDesk.Application.Common;
using FlowDesk.Domain.Common;
using FlowDesk.Domain.Projects;
using FluentValidation;

namespace FlowDesk.Application.Projects;

public enum ProjectSort
{
    Name,
    DueDate,
    CreatedAt
}

public sealed class ProjectQuery : PagedQuery
{
    public ProjectStatus? Status { get; init; }
    public Priority? Priority { get; init; }
    public Guid? CustomerId { get; init; }
    public ProjectSort Sort { get; init; }
    /// <summary>The caller's local date, which decides what counts as overdue.</summary>
    public DateOnly? Today { get; init; }
}

public sealed class ProjectQueryValidator : PagedQueryValidator<ProjectQuery>;

public sealed record SaveProjectRequest(
    string Name, string? Description, Guid? CustomerId, Guid? LeadId, IReadOnlyList<Guid>? MemberIds,
    DateOnly? StartDate, DateOnly? DueDate, Priority? Priority, ProjectStatus? Status);

public sealed class SaveProjectRequestValidator : AbstractValidator<SaveProjectRequest>
{
    public SaveProjectRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Project.NameMaxLength);
        RuleFor(x => x.Description).MaximumLength(Project.DescriptionMaxLength);
        RuleFor(x => x.LeadId).NotEmpty();
        RuleFor(x => x.MemberIds).Must(ids => ids is null || ids.Count <= 200).WithMessage("Choose at most 200 people.");
        RuleFor(x => x.DueDate).GreaterThanOrEqualTo(x => x.StartDate)
            .When(x => x.StartDate is not null && x.DueDate is not null)
            .WithMessage("The due date cannot be before the start date.");
        RuleFor(x => x.Priority).NotNull();
        RuleFor(x => x.Status).NotNull();
    }
}

/// <summary>Counts of tasks that are not archived. Progress is the share that is done, rounded down.</summary>
public sealed record TaskStats(int Total, int ToDo, int InProgress, int Review, int Done, int Overdue)
{
    public int Progress => Total == 0 ? 0 : 100 * Done / Total;
}

public sealed record PersonDto(Guid Id, string FullName);

public sealed record ProjectListItem(
    Guid Id, string Name, Guid? CustomerId, string? CustomerName, PersonDto Lead, int TeamSize,
    DateOnly? StartDate, DateOnly? DueDate, Priority Priority, ProjectStatus Status, TaskStats Tasks);

/// <summary>What the caller may do here, decided by the server.</summary>
public sealed record ProjectPermissions(bool Administer, bool Manage, bool Contribute);

public sealed record ProjectDto(
    Guid Id, string Name, string? Description, Guid? CustomerId, string? CustomerName,
    PersonDto Lead, IReadOnlyList<PersonDto> Team, DateOnly? StartDate, DateOnly? DueDate,
    Priority Priority, ProjectStatus Status, DateTimeOffset CreatedAt, TaskStats Tasks, ProjectPermissions Can);
