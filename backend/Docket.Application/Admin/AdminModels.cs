namespace Docket.Application.Admin;

public sealed record AdminUserResponse(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    bool IsActive,
    DateTimeOffset CreatedAtUtc);

public sealed record ChangeRoleRequest(string Role);

public sealed record SetActiveRequest(bool IsActive);

public sealed record AdminAuditEntryResponse(
    Guid Id,
    Guid ActorId,
    string ActorEmail,
    string ActorName,
    string Action,
    Guid TargetUserId,
    string TargetEmail,
    string TargetName,
    DateTimeOffset CreatedAtUtc);

public enum AdminMutationStatus
{
    Updated,
    NotFound,
    Invalid,
    Conflict
}

public sealed record AdminMutationResult(AdminMutationStatus Status, string? ErrorCode)
{
    public static AdminMutationResult Updated() => new(AdminMutationStatus.Updated, null);

    public static AdminMutationResult NotFound() => new(AdminMutationStatus.NotFound, "user_not_found");

    public static AdminMutationResult Invalid(string errorCode) => new(AdminMutationStatus.Invalid, errorCode);

    public static AdminMutationResult Conflict(string errorCode) => new(AdminMutationStatus.Conflict, errorCode);
}

public interface IAdminService
{
    Task<IReadOnlyList<AdminUserResponse>> ListUsersAsync(CancellationToken cancellationToken);

    Task<AdminMutationResult> SetRoleAsync(
        Guid actorId,
        Guid targetUserId,
        string role,
        CancellationToken cancellationToken);

    Task<AdminMutationResult> SetActiveAsync(
        Guid actorId,
        Guid targetUserId,
        bool isActive,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AdminAuditEntryResponse>> ListAuditAsync(
        int take,
        CancellationToken cancellationToken);
}
