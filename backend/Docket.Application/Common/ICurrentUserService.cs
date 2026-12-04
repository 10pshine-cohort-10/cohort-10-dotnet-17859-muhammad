namespace Docket.Application.Common;

public interface ICurrentUserService
{
    Guid? UserId { get; }

    bool IsAdmin { get; }
}
