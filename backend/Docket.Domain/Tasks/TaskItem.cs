namespace Docket.Domain.Tasks;

public sealed class TaskItem
{
    public Guid Id { get; set; }

    public Guid OwnerId { get; set; }

    public Guid? AssigneeId { get; set; }

    public Guid? CategoryId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public TaskState Status { get; set; } = TaskState.Todo;

    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    public DateTimeOffset? DueDateUtc { get; set; }

    public DateTimeOffset? CompletedAtUtc { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }

    public DateTimeOffset? DeletedAtUtc { get; set; }

    /// <summary>Concurrency token used to detect lost updates.</summary>
    public byte[] RowVersion { get; set; } = [];
}
