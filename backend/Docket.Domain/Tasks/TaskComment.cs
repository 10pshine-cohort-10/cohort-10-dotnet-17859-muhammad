namespace Docket.Domain.Tasks;

public sealed class TaskComment
{
    public Guid Id { get; set; }

    public Guid TaskId { get; set; }

    public TaskItem Task { get; set; } = null!;

    public Guid AuthorId { get; set; }

    public string Body { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; set; }
}
