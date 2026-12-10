using Microsoft.AspNetCore.Identity;

namespace Docket.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; set; }

    /// <summary>Deactivated accounts keep their data but cannot sign in or refresh.</summary>
    public bool IsActive { get; set; } = true;
}
