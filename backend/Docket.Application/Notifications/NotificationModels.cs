namespace Docket.Application.Notifications;

public sealed record NotificationResponse(
    Guid Id,
    string Type,
    string Title,
    string? Body,
    Guid? TaskId,
    bool IsRead,
    DateTimeOffset CreatedAtUtc);

public sealed record NotificationListResponse(
    IReadOnlyList<NotificationResponse> Items,
    int Unread);

public sealed record NotificationSummary(int Unread);

public interface INotificationService
{
    Task<NotificationListResponse> ListAsync(
        Guid userId,
        bool unreadOnly,
        int take,
        CancellationToken cancellationToken);

    Task<NotificationSummary> GetSummaryAsync(Guid userId, CancellationToken cancellationToken);

    Task<bool> MarkReadAsync(Guid userId, Guid notificationId, CancellationToken cancellationToken);

    Task<int> MarkAllReadAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>Creates notifications from domain events.</summary>
public interface INotificationPublisher
{
    Task PublishTaskAssignedAsync(
        Guid recipientId,
        Guid taskId,
        string taskTitle,
        string assignerName,
        CancellationToken cancellationToken);
}
