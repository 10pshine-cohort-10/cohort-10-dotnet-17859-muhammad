using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Docket.Application.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Docket.Api.Controllers;

[ApiController]
[Route("api/v1/notifications")]
[Authorize]
public sealed class NotificationsController(INotificationService notificationService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<NotificationListResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<NotificationListResponse>> List(
        [FromQuery] bool unreadOnly,
        [FromQuery] int take,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        return Ok(await notificationService.ListAsync(
            userId,
            unreadOnly,
            take == 0 ? 50 : take,
            cancellationToken));
    }

    [HttpGet("summary")]
    [ProducesResponseType<NotificationSummary>(StatusCodes.Status200OK)]
    public async Task<ActionResult<NotificationSummary>> Summary(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        return Ok(await notificationService.GetSummaryAsync(userId, cancellationToken));
    }

    [HttpPost("{id:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        return await notificationService.MarkReadAsync(userId, id, cancellationToken)
            ? NoContent()
            : NotFoundProblem();
    }

    [HttpPost("read-all")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> MarkAllRead(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var marked = await notificationService.MarkAllReadAsync(userId, cancellationToken);
        return Ok(new { marked });
    }

    private bool TryGetUserId(out Guid userId)
        => Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);

    private ObjectResult NotFoundProblem()
    {
        var problem = new ProblemDetails
        {
            Status = 404,
            Title = "The notification could not be found.",
            Type = "https://httpstatuses.com/404"
        };
        problem.Extensions["code"] = "not_found";

        return new ObjectResult(problem) { StatusCode = 404 };
    }
}
