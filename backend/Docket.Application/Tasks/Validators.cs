using Docket.Domain.Tasks;
using FluentValidation;

namespace Docket.Application.Tasks;

public sealed class CreateTaskRequestValidator : AbstractValidator<CreateTaskRequest>
{
    public CreateTaskRequestValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Description)
            .MaximumLength(4000);

        RuleFor(x => x.Status)
            .Must(IsValidState)
            .When(request => !string.IsNullOrWhiteSpace(request.Status))
            .WithMessage("Status must be Todo, InProgress, or Done.");

        RuleFor(x => x.Priority)
            .Must(IsValidPriority)
            .When(request => !string.IsNullOrWhiteSpace(request.Priority))
            .WithMessage("Priority must be Low, Medium, or High.");
    }

    internal static bool IsValidState(string? value)
        => Enum.TryParse<TaskState>(value, true, out var state) && Enum.IsDefined(state);

    internal static bool IsValidPriority(string? value)
        => Enum.TryParse<TaskPriority>(value, true, out var priority) && Enum.IsDefined(priority);
}

public sealed class UpdateTaskRequestValidator : AbstractValidator<UpdateTaskRequest>
{
    public UpdateTaskRequestValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Description)
            .MaximumLength(4000);

        RuleFor(x => x.Status)
            .Must(CreateTaskRequestValidator.IsValidState)
            .When(request => !string.IsNullOrWhiteSpace(request.Status))
            .WithMessage("Status must be Todo, InProgress, or Done.");

        RuleFor(x => x.Priority)
            .Must(CreateTaskRequestValidator.IsValidPriority)
            .When(request => !string.IsNullOrWhiteSpace(request.Priority))
            .WithMessage("Priority must be Low, Medium, or High.");

        RuleFor(x => x.RowVersion)
            .NotEmpty()
            .WithMessage("The task version is missing. Reload the task and try again.");
    }
}

public sealed class UpsertCategoryRequestValidator : AbstractValidator<UpsertCategoryRequest>
{
    public UpsertCategoryRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(60);
    }
}

public sealed class AddTaskCommentRequestValidator : AbstractValidator<AddTaskCommentRequest>
{
    public AddTaskCommentRequestValidator()
    {
        RuleFor(x => x.Body)
            .NotEmpty()
            .MaximumLength(2000);
    }
}

