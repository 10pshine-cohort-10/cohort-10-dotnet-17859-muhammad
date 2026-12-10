using Docket.Application.Admin;
using Docket.Application.Auth;
using Docket.Domain.Admin;
using Docket.Infrastructure.Identity;
using Docket.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Docket.Infrastructure.Admin;

public sealed class AdminService(
    UserManager<ApplicationUser> userManager,
    DocketDbContext database,
    TimeProvider clock) : IAdminService
{
    public async Task<IReadOnlyList<AdminUserResponse>> ListUsersAsync(CancellationToken cancellationToken)
    {
        var users = await database.Users
            .AsNoTracking()
            .OrderBy(user => user.Email)
            .ToListAsync(cancellationToken);

        var assignments = await (
                from userRole in database.UserRoles
                join role in database.Roles on userRole.RoleId equals role.Id
                select new { userRole.UserId, role.Name })
            .ToListAsync(cancellationToken);

        var rolesByUser = assignments
            .GroupBy(assignment => assignment.UserId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group
                    .Select(assignment => assignment.Name!)
                    .OrderBy(name => name, StringComparer.Ordinal)
                    .ToArray());

        return users
            .Select(user => new AdminUserResponse(
                user.Id,
                user.Email ?? string.Empty,
                user.DisplayName,
                rolesByUser.GetValueOrDefault(user.Id, []),
                user.IsActive,
                user.CreatedAtUtc))
            .ToList();
    }

    public async Task<AdminMutationResult> SetRoleAsync(
        Guid actorId,
        Guid targetUserId,
        string role,
        CancellationToken cancellationToken)
    {
        if (!Roles.All.Contains(role, StringComparer.Ordinal))
        {
            return AdminMutationResult.Invalid("invalid_role");
        }

        if (actorId == targetUserId)
        {
            return AdminMutationResult.Conflict("cannot_modify_self");
        }

        var target = await userManager.FindByIdAsync(targetUserId.ToString());
        if (target is null)
        {
            return AdminMutationResult.NotFound();
        }

        var currentRoles = await userManager.GetRolesAsync(target);
        var isAdmin = currentRoles.Contains(Roles.Admin, StringComparer.Ordinal);
        var shouldBeAdmin = role == Roles.Admin;

        if (isAdmin == shouldBeAdmin)
        {
            return AdminMutationResult.Updated();
        }

        if (isAdmin && await CountActiveAdminsAsync(cancellationToken) <= 1)
        {
            return AdminMutationResult.Conflict("last_admin");
        }

        var removal = await userManager.RemoveFromRolesAsync(target, currentRoles);
        if (!removal.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not remove the current roles: {Describe(removal)}");
        }

        var addition = await userManager.AddToRoleAsync(target, role);
        if (!addition.Succeeded)
        {
            throw new InvalidOperationException($"Could not assign the '{role}' role: {Describe(addition)}");
        }

        await WriteAuditAsync(
            actorId,
            targetUserId,
            shouldBeAdmin ? "user_promoted" : "user_demoted",
            cancellationToken);

        return AdminMutationResult.Updated();
    }

    public async Task<AdminMutationResult> SetActiveAsync(
        Guid actorId,
        Guid targetUserId,
        bool isActive,
        CancellationToken cancellationToken)
    {
        if (actorId == targetUserId)
        {
            return AdminMutationResult.Conflict("cannot_modify_self");
        }

        var target = await userManager.FindByIdAsync(targetUserId.ToString());
        if (target is null)
        {
            return AdminMutationResult.NotFound();
        }

        if (target.IsActive == isActive)
        {
            return AdminMutationResult.Updated();
        }

        if (!isActive &&
            await userManager.IsInRoleAsync(target, Roles.Admin) &&
            await CountActiveAdminsAsync(cancellationToken) <= 1)
        {
            return AdminMutationResult.Conflict("last_admin");
        }

        target.IsActive = isActive;
        var update = await userManager.UpdateAsync(target);
        if (!update.Succeeded)
        {
            throw new InvalidOperationException($"Could not update the account: {Describe(update)}");
        }

        if (!isActive)
        {
            // An access token may live for a few more minutes, but the refresh token is what
            // keeps the session alive, so revoke every live token for this user now.
            await database.RefreshTokens
                .Where(token => token.UserId == targetUserId && token.RevokedAtUtc == null)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(token => token.RevokedAtUtc, clock.GetUtcNow()),
                    cancellationToken);
        }

        await WriteAuditAsync(
            actorId,
            targetUserId,
            isActive ? "user_activated" : "user_deactivated",
            cancellationToken);

        return AdminMutationResult.Updated();
    }

    public async Task<IReadOnlyList<AdminAuditEntryResponse>> ListAuditAsync(
        int take,
        CancellationToken cancellationToken)
    {
        var entries = await database.AdminAuditEntries
            .AsNoTracking()
            .OrderByDescending(entry => entry.CreatedAtUtc)
            .Take(Math.Clamp(take, 1, 200))
            .ToListAsync(cancellationToken);

        var involved = entries
            .SelectMany(entry => new[] { entry.ActorId, entry.TargetUserId })
            .Distinct()
            .ToList();

        var users = await database.Users
            .AsNoTracking()
            .Where(user => involved.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, cancellationToken);

        return entries
            .Select(entry =>
            {
                var actor = users.GetValueOrDefault(entry.ActorId);
                var target = users.GetValueOrDefault(entry.TargetUserId);
                return new AdminAuditEntryResponse(
                    entry.Id,
                    entry.ActorId,
                    actor?.Email ?? string.Empty,
                    actor?.DisplayName ?? string.Empty,
                    entry.Action,
                    entry.TargetUserId,
                    target?.Email ?? string.Empty,
                    target?.DisplayName ?? string.Empty,
                    entry.CreatedAtUtc);
            })
            .ToList();
    }

    private async Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken)
    {
        var adminRoleId = await database.Roles
            .Where(role => role.Name == Roles.Admin)
            .Select(role => (Guid?)role.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (adminRoleId is null)
        {
            return 0;
        }

        return await (
                from userRole in database.UserRoles
                join user in database.Users on userRole.UserId equals user.Id
                where userRole.RoleId == adminRoleId.Value && user.IsActive
                select userRole)
            .CountAsync(cancellationToken);
    }

    private async Task WriteAuditAsync(
        Guid actorId,
        Guid targetUserId,
        string action,
        CancellationToken cancellationToken)
    {
        database.AdminAuditEntries.Add(new AdminAuditEntry
        {
            Id = Guid.NewGuid(),
            ActorId = actorId,
            TargetUserId = targetUserId,
            Action = action,
            CreatedAtUtc = clock.GetUtcNow()
        });

        await database.SaveChangesAsync(cancellationToken);
    }

    private static string Describe(IdentityResult result)
        => string.Join("; ", result.Errors.Select(error => error.Description));
}
