
namespace Docket.Application.Tasks;

public sealed record TaskResponse(
    Guid Id,
    string Title,
    string? Description,
    string Status,
    string Priority,
    Guid? CategoryId,
    string? CategoryName,
    Guid? AssigneeId,
    string? AssigneeEmail,
    string? AssigneeName,
    DateTimeOffset? DueDateUtc,
    DateTimeOffset? CompletedAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    string RowVersion);

public sealed record PagedTasksResponse(
    IReadOnlyList<TaskResponse> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateTaskRequest(
    string Title,
    string? Description,
    string? Status,
    string? Priority,
    Guid? CategoryId,
    Guid? AssigneeId,
    DateTimeOffset? DueDateUtc);

public sealed record UpdateTaskRequest(
    string Title,
    string? Description,
    string? Status,
    string? Priority,
    Guid? CategoryId,
    Guid? AssigneeId,
    DateTimeOffset? DueDateUtc,
    string RowVersion);

public sealed record TaskQueryRequest(
    string? Status,
    string? Priority,
    Guid? CategoryId,
    Guid? AssigneeId,
    string? Search,
    DateTimeOffset? DueFrom,
    DateTimeOffset? DueTo,
    string? SortBy,
    string? SortDir,
    int Page = 1,
    int PageSize = 25);

public enum TaskMutationStatus
{
    Updated,
    NotFound,
    Invalid,
    Conflict
}

public sealed record TaskMutationResult(TaskMutationStatus Status, TaskResponse? Task, string? ErrorCode)
{
    public static TaskMutationResult Updated(TaskResponse task) => new(TaskMutationStatus.Updated, task, null);

    public static TaskMutationResult NotFound() => new(TaskMutationStatus.NotFound, null, null);

    public static TaskMutationResult Invalid(string errorCode) => new(TaskMutationStatus.Invalid, null, errorCode);

    public static TaskMutationResult Conflict() => new(TaskMutationStatus.Conflict, null, "concurrency_conflict");
}

public sealed record AssignableUser(Guid Id, string Email, string DisplayName);

public sealed record TaskCommentResponse(
    Guid Id,
    Guid TaskId,
    string AuthorEmail,
    string? AuthorName,
    string Body,
    DateTimeOffset CreatedAtUtc);

public sealed record AddTaskCommentRequest(string Body);

public sealed record BulkTasksRequest(IReadOnlyList<Guid> Ids, string Action);

public sealed record BulkTasksResult(int Updated, int Deleted);

public interface ITaskService
{
    Task<PagedTasksResponse> ListAsync(TaskQueryRequest query, CancellationToken cancellationToken);

    Task<TaskResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<TaskMutationResult> CreateAsync(CreateTaskRequest request, CancellationToken cancellationToken);

    Task<TaskMutationResult> UpdateAsync(Guid id, UpdateTaskRequest request, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);

    public Task<IReadOnlyList<TaskCommentResponse>?> GetCommentsAsync(Guid id, CancellationToken cancellationToken);

    Task<TaskCommentResponse?> AddCommentAsync(Guid id, string body, CancellationToken cancellationToken);

    Task<TaskMutationResult> DuplicateAsync(Guid id, CancellationToken cancellationToken);

    Task<BulkTasksResult> BulkAsync(BulkTasksRequest request, CancellationToken cancellationToken);
}
