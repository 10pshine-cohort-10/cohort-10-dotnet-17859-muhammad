using Docket.Application.Common;
using Docket.Application.Notifications;
using Docket.Domain.Notifications;
using Docket.Infrastructure.Persistence;

namespace Docket.Infrastructure.Notifications;

public sealed class NotificationPublisher(
    DocketDbContext database,
    IRealtimeNotifier realtime,
    TimeProvider clock) : INotificationPublisher
{
    public async Task PublishTaskAssignedAsync(
        Guid recipientId,
        Guid taskId,
        string taskTitle,
        string assignerName,
        CancellationToken cancellationToken)
    {
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            UserId = recipientId,
            Type = "task_assigned",
            Title = $"{assignerName} assigned you a task",
            Body = taskTitle,
            TaskId = taskId,
            IsRead = false,
            CreatedAtUtc = clock.GetUtcNow()
        };

        database.Notifications.Add(notification);
        await database.SaveChangesAsync(cancellationToken);

        var payload = new NotificationResponse(
            notification.Id,
            notification.Type,
            notification.Title,
            notification.Body,
            notification.TaskId,
            notification.IsRead,
            notification.CreatedAtUtc);

        await realtime.NotifyUserAsync(
            recipientId,
            RealtimeEvents.NotificationCreated,
            payload,
            cancellationToken);
    }
}
