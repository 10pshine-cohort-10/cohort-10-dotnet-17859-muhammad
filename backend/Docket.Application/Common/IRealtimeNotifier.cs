namespace Docket.Application.Common;

/// <summary>Pushes realtime events to a user's connected clients.</summary>
public interface IRealtimeNotifier
{
    Task NotifyUserAsync(
        Guid userId,
        string eventName,
        object? payload,
        CancellationToken cancellationToken);
}

public static class RealtimeEvents
{
    public const string TaskCreated = "task.created";
    public const string TaskUpdated = "task.updated";
    public const string TaskDeleted = "task.deleted";
    public const string NotificationCreated = "notification.created";
}
