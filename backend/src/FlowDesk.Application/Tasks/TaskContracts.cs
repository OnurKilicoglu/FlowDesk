using FlowDesk.Application.Projects;
using FlowDesk.Domain.Common;
using FlowDesk.Domain.Tasks;
using FluentValidation;

namespace FlowDesk.Application.Tasks;

public interface ITaskFields
{
    string Title { get; }
    string? Description { get; }
    Guid? AssigneeId { get; }
    Priority? Priority { get; }
    DateOnly? StartDate { get; }
    DateOnly? DueDate { get; }
    IReadOnlyList<string>? Labels { get; }
}

public sealed record CreateTaskRequest(
    string Title, string? Description, Guid? AssigneeId, Priority? Priority,
    DateOnly? StartDate, DateOnly? DueDate, IReadOnlyList<string>? Labels, TaskItemStatus? Status) : ITaskFields;

/// <summary><c>Version</c> is the one last read; if the task changed since, the update is refused.</summary>
public sealed record UpdateTaskRequest(
    string Title, string? Description, Guid? AssigneeId, Priority? Priority,
    DateOnly? StartDate, DateOnly? DueDate, IReadOnlyList<string>? Labels, uint? Version) : ITaskFields;

/// <summary>Places the task right below <c>AfterTaskId</c>, or on top of the column when it is null.</summary>
public sealed record MoveTaskRequest(TaskItemStatus? Status, Guid? AfterTaskId, uint? Version);

public sealed record AddCommentRequest(string Body);

public abstract class TaskFieldsValidator<T> : AbstractValidator<T> where T : ITaskFields
{
    protected TaskFieldsValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(TaskItem.TitleMaxLength);
        RuleFor(x => x.Description).MaximumLength(TaskItem.DescriptionMaxLength);
        RuleFor(x => x.Priority).NotNull();
        RuleFor(x => x.DueDate).GreaterThanOrEqualTo(x => x.StartDate)
            .When(x => x.StartDate is not null && x.DueDate is not null)
            .WithMessage("The due date cannot be before the start date.");
        RuleFor(x => x.Labels).Must(labels => labels is null || (labels.Count <= TaskItem.MaxLabels
                && labels.All(l => !string.IsNullOrWhiteSpace(l) && l.Trim().Length <= TaskItem.LabelMaxLength)))
            .WithMessage("Use at most 8 labels of up to 30 characters.");
    }
}

public sealed class CreateTaskRequestValidator : TaskFieldsValidator<CreateTaskRequest>;

public sealed class UpdateTaskRequestValidator : TaskFieldsValidator<UpdateTaskRequest>
{
    public UpdateTaskRequestValidator() => RuleFor(x => x.Version).NotNull();
}

public sealed class MoveTaskRequestValidator : AbstractValidator<MoveTaskRequest>
{
    public MoveTaskRequestValidator()
    {
        RuleFor(x => x.Status).NotNull();
        RuleFor(x => x.Version).NotNull();
    }
}

public sealed class AddCommentRequestValidator : AbstractValidator<AddCommentRequest>
{
    public AddCommentRequestValidator() => RuleFor(x => x.Body).NotEmpty().MaximumLength(TaskComment.BodyMaxLength);
}

public sealed record TaskDto(
    Guid Id, Guid ProjectId, string ProjectName, string Title, TaskItemStatus Status, Priority Priority,
    PersonDto? Assignee, DateOnly? StartDate, DateOnly? DueDate, IReadOnlyList<string> Labels,
    int CommentCount, DateTimeOffset? CompletedAt, uint Version);

public sealed record CommentDto(Guid Id, PersonDto Author, string Body, DateTimeOffset CreatedAt);

/// <summary><c>Edit</c> covers every field including the assignee; <c>Move</c> covers status and position.</summary>
public sealed record TaskPermissions(bool Edit, bool Move, bool Comment, bool Archive);

public sealed record TaskDetailDto(
    TaskDto Task, string? Description, PersonDto CreatedBy, DateTimeOffset CreatedAt, DateTimeOffset? ArchivedAt,
    IReadOnlyList<PersonDto> Team, IReadOnlyList<CommentDto> Comments, TaskPermissions Can);
