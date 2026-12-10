using Docket.Application.Notifications;
using Docket.Domain.Notifications;
using Docket.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Docket.Infrastructure.Notifications;

public sealed class NotificationService(
    DocketDbContext database,
    TimeProvider clock) : INotificationService
{
    public async Task<NotificationListResponse> ListAsync(
        Guid userId,
        bool unreadOnly,
        int take,
        CancellationToken cancellationToken)
    {
        var unread = await database.Notifications
            .CountAsync(item => item.UserId == userId && !item.IsRead, cancellationToken);

        var query = database.Notifications
            .AsNoTracking()
            .Where(item => item.UserId == userId);

        if (unreadOnly)
        {
            query = query.Where(item => !item.IsRead);
        }

        var notifications = await query
            .OrderByDescending(item => item.CreatedAtUtc)
            .Take(Math.Clamp(take, 1, 100))
            .ToListAsync(cancellationToken);

        return new NotificationListResponse(notifications.Select(Map).ToList(), unread);
    }

    public async Task<NotificationSummary> GetSummaryAsync(Guid userId, CancellationToken cancellationToken)
    {
        var unread = await database.Notifications
            .CountAsync(item => item.UserId == userId && !item.IsRead, cancellationToken);

        return new NotificationSummary(unread);
    }

    public async Task<bool> MarkReadAsync(
        Guid userId,
        Guid notificationId,
        CancellationToken cancellationToken)
    {
        var notification = await database.Notifications.FirstOrDefaultAsync(
            item => item.Id == notificationId && item.UserId == userId,
            cancellationToken);

        if (notification is null)
        {
            return false;
        }

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAtUtc = clock.GetUtcNow();
            await database.SaveChangesAsync(cancellationToken);
        }

        return true;
    }

    public async Task<int> MarkAllReadAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        return await database.Notifications
            .Where(item => item.UserId == userId && !item.IsRead)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.IsRead, true)
                    .SetProperty(item => item.ReadAtUtc, now),
                cancellationToken);
    }

    private static NotificationResponse Map(Notification notification)
        => new(
            notification.Id,
            notification.Type,
            notification.Title,
            notification.Body,
            notification.TaskId,
            notification.IsRead,
            notification.CreatedAtUtc);
}
