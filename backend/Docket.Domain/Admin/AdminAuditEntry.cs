namespace Docket.Domain.Admin;

/// <summary>A record of a privileged change made from the admin area.</summary>
public sealed class AdminAuditEntry
{
    public Guid Id { get; set; }

    public Guid ActorId { get; set; }

    public Guid TargetUserId { get; set; }

    public string Action { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; set; }
}
