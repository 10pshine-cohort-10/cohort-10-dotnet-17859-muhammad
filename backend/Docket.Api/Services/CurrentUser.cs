using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Docket.Application.Auth;
using Docket.Application.Common;

namespace Docket.Api.Services;

internal sealed class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public Guid? UserId
    {
        get
        {
            var value = Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public bool IsAdmin => Principal?.IsInRole(Roles.Admin) ?? false;
}
