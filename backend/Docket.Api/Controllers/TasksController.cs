using Docket.Application.Tasks;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Docket.Api.Controllers;

[ApiController]
[Route("api/v1/tasks")]
[Authorize]
public sealed class TasksController(
    ITaskService taskService,
    IValidator<CreateTaskRequest> createValidator,
    IValidator<UpdateTaskRequest> updateValidator,
    IValidator<AddTaskCommentRequest> commentValidator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedTasksResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedTasksResponse>> List(
        [FromQuery] TaskQueryRequest query,
        CancellationToken cancellationToken)
        => Ok(await taskService.ListAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<TaskResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        var task = await taskService.GetByIdAsync(id, cancellationToken);
        return task is null ? NotFoundProblem() : Ok(task);
    }

    [HttpPost]
    [ProducesResponseType<TaskResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskResponse>> Create(
        CreateTaskRequest request,
        CancellationToken cancellationToken)
    {
        var validation = await createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ValidationProblem(ToValidationProblem(validation));
        }

        var result = await taskService.CreateAsync(request, cancellationToken);
        return result.Status switch
        {
            TaskMutationStatus.Updated => CreatedAtAction(
                nameof(Get),
                new { id = result.Task!.Id },
                result.Task),
            TaskMutationStatus.Invalid => InvalidRequest(result.ErrorCode!),
            _ => NotFoundProblem()
        };
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<TaskResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TaskResponse>> Update(
        Guid id,
        UpdateTaskRequest request,
        CancellationToken cancellationToken)
    {
        var validation = await updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ValidationProblem(ToValidationProblem(validation));
        }

        var result = await taskService.UpdateAsync(id, request, cancellationToken);
        return result.Status switch
        {
            TaskMutationStatus.Updated => Ok(result.Task!),
            TaskMutationStatus.NotFound => NotFoundProblem(),
            TaskMutationStatus.Invalid => InvalidRequest(result.ErrorCode!),
            TaskMutationStatus.Conflict => ToErrorResult(
                409,
                "concurrency_conflict",
                "This task changed elsewhere. Reload to get the latest version."),
            _ => NotFoundProblem()
        };
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
        => await taskService.DeleteAsync(id, cancellationToken)
            ? NoContent()
            : NotFoundProblem();

    [HttpGet("{id:guid}/comments")]
    [ProducesResponseType<IReadOnlyList<TaskCommentResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<TaskCommentResponse>>> Comments(
        Guid id,
        CancellationToken cancellationToken)
    {
        var comments = await taskService.GetCommentsAsync(id, cancellationToken);
        return comments is null ? NotFoundProblem() : Ok(comments);
    }

    [HttpPost("{id:guid}/comments")]
    [ProducesResponseType<TaskCommentResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskCommentResponse>> AddComment(
        Guid id,
        AddTaskCommentRequest request,
        CancellationToken cancellationToken)
    {
        var validation = await commentValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ValidationProblem(ToValidationProblem(validation));
        }

        var comment = await taskService.AddCommentAsync(id, request.Body, cancellationToken);
        return comment is null ? NotFoundProblem() : CreatedAtAction(nameof(Comments), new { id }, comment);
    }

    [HttpPost("{id:guid}/duplicate")]
    [ProducesResponseType<TaskResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskResponse>> Duplicate(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await taskService.DuplicateAsync(id, cancellationToken);
        return result.Status switch
        {
            TaskMutationStatus.Updated => CreatedAtAction(
                nameof(Get),
                new { id = result.Task!.Id },
                result.Task),
            _ => NotFoundProblem()
        };
    }

    [HttpPost("bulk")]
    [ProducesResponseType<BulkTasksResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<BulkTasksResult>> Bulk(
        BulkTasksRequest request,
        CancellationToken cancellationToken)
        => Ok(await taskService.BulkAsync(request, cancellationToken));

    private ObjectResult NotFoundProblem()
        => ToErrorResult(404, "not_found", "The task could not be found.");

    private ObjectResult InvalidRequest(string errorCode)
        => ToErrorResult(400, errorCode, MessageFor(errorCode));

    private static string MessageFor(string errorCode)
        => errorCode switch
        {
            "invalid_assignee" => "You can only assign tasks to yourself or an existing user.",
            "invalid_category" => "The category does not exist for this owner.",
            "invalid_row_version" => "The task version is missing or malformed.",
            _ => "The request could not be processed."
        };

    private static ValidationProblemDetails ToValidationProblem(ValidationResult validation)
    {
        var errors = validation.Errors
            .GroupBy(error => error.PropertyName)
            .ToDictionary(
                group => group.Key,
                group => group.Select(error => error.ErrorMessage).ToArray());

        return new ValidationProblemDetails(errors);
    }

    private static ObjectResult ToErrorResult(int statusCode, string code, string message)
    {
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = message,
            Type = $"https://httpstatuses.com/{statusCode}"
        };
        problem.Extensions["code"] = code;

        return new ObjectResult(problem) { StatusCode = statusCode };
    }
}
