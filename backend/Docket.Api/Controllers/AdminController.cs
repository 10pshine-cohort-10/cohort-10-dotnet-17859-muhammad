using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Docket.Application.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Docket.Api.Controllers;

[ApiController]
[Route("api/v1/admin")]
[Authorize(Policy = "AdminOnly")]
public sealed class AdminController(IAdminService adminService) : ControllerBase
{
    [HttpGet("ping")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult Ping() => Ok(new { status = "ok" });

    [HttpGet("users")]
    [ProducesResponseType<IReadOnlyList<AdminUserResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AdminUserResponse>>> Users(
        CancellationToken cancellationToken)
        => Ok(await adminService.ListUsersAsync(cancellationToken));

    [HttpPut("users/{id:guid}/role")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeRole(
        Guid id,
        ChangeRoleRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetActorId(out var actorId))
        {
            return Unauthorized();
        }

        var result = await adminService.SetRoleAsync(actorId, id, request.Role, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPut("users/{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetActive(
        Guid id,
        SetActiveRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetActorId(out var actorId))
        {
            return Unauthorized();
        }

        var result = await adminService.SetActiveAsync(actorId, id, request.IsActive, cancellationToken);
        return ToActionResult(result);
    }

    [HttpGet("audit")]
    [ProducesResponseType<IReadOnlyList<AdminAuditEntryResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AdminAuditEntryResponse>>> Audit(
        [FromQuery] int take,
        CancellationToken cancellationToken)
        => Ok(await adminService.ListAuditAsync(take == 0 ? 50 : take, cancellationToken));

    private bool TryGetActorId(out Guid actorId)
        => Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out actorId);

    private IActionResult ToActionResult(AdminMutationResult result)
        => result.Status switch
        {
            AdminMutationStatus.Updated => NoContent(),
            AdminMutationStatus.NotFound => Problem(404, result.ErrorCode!, "The user could not be found."),
            AdminMutationStatus.Invalid => Problem(400, result.ErrorCode!, MessageFor(result.ErrorCode!)),
            AdminMutationStatus.Conflict => Problem(409, result.ErrorCode!, MessageFor(result.ErrorCode!)),
            _ => Problem(400, "invalid_request", "The request could not be processed.")
        };

    private static string MessageFor(string errorCode)
        => errorCode switch
        {
            "invalid_role" => "The role must be Admin or User.",
            "cannot_modify_self" => "You cannot change your own role or active state.",
            "last_admin" => "At least one active admin must remain.",
            _ => "The request could not be processed."
        };

    private ObjectResult Problem(int statusCode, string code, string message)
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
