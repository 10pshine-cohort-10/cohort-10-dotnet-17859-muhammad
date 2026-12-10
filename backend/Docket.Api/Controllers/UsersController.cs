using Docket.Application.Tasks;
using Docket.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Docket.Api.Controllers;

[ApiController]
[Route("api/v1/users")]
[Authorize(Policy = "AdminOnly")]
public sealed class UsersController(DocketDbContext database) : ControllerBase
{
    [HttpGet("assignable")]
    [ProducesResponseType<IReadOnlyList<AssignableUser>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AssignableUser>>> Assignable(
        CancellationToken cancellationToken)
        => Ok(await database.Users
            .Where(user => user.IsActive)
            .OrderBy(user => user.Email)
            .Select(user => new AssignableUser(user.Id, user.Email!, user.DisplayName))
            .ToListAsync(cancellationToken));
}
