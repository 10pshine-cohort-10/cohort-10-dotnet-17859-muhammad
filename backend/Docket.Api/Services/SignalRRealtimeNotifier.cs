using Docket.Api.Realtime;
using Docket.Application.Common;
using Microsoft.AspNetCore.SignalR;

namespace Docket.Api.Services;

internal sealed class SignalRRealtimeNotifier(
    IHubContext<NotificationsHub> hub,
    ILogger<SignalRRealtimeNotifier> logger) : IRealtimeNotifier
{
    public async Task NotifyUserAsync(
        Guid userId,
        string eventName,
        object? payload,
        CancellationToken cancellationToken)
    {
        try
        {
            await hub.Clients
                .Group(NotificationsHub.GroupFor(userId))
                .SendAsync(eventName, payload, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The write already committed. A delivery failure must never turn a successful
            // request into a 500, so log it and let the client recover on its next fetch.
            logger.LogWarning(
                exception,
                "Could not deliver realtime event {EventName} to user {UserId}.",
                eventName,
                userId);
        }
    }
}
