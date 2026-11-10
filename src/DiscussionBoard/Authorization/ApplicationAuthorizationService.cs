using System.Security.Claims;
using DiscussionBoard.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace DiscussionBoard.Authorization;

public class ApplicationAuthorizationService : IApplicationAuthorizationService
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly IAuthorizationService _authorization;

    public ApplicationAuthorizationService(UserManager<ApplicationUser> users, IAuthorizationService authorization)
    {
        _users = users;
        _authorization = authorization;
    }

    public async Task<bool> CanEditAsync(ClaimsPrincipal principal, DiscussionBase resource)
    {
        AuthorizationResult result = await _authorization.AuthorizeAsync(
            principal, resource, ApplicationAuthorizationPolicies.IsOwnerOrAdmin);
        return result.Succeeded;
    }

    public async Task<IdentityResult> AddRoleAsync(ClaimsPrincipal actingUser, string targetUserId, string roleName)
    {
        var (target, error) = await ValidateAsync(actingUser, targetUserId, roleName);
        if (error is not null) return error;

        if (await _users.IsInRoleAsync(target!, roleName))
            return Fail("That user is already an admin.");

        return await _users.AddToRoleAsync(target!, roleName);
    }

    public async Task<IdentityResult> RemoveRoleAsync(ClaimsPrincipal actingUser, string targetUserId, string roleName)
    {
        var (target, error) = await ValidateAsync(actingUser, targetUserId, roleName);
        if (error is not null) return error;

        if (_users.GetUserId(actingUser) == target!.Id)
            return Fail("You can't remove your own Admin role.");

        if (!await _users.IsInRoleAsync(target, roleName))
            return Fail("That userr is not an admin.");

        IList<ApplicationUser> admins = await _users.GetUsersInRoleAsync(ApplicationRoles.Admin);
        if (admins.Count <= 1)
            return Fail("You cannot remove the admin.");

        return await _users.RemoveFromRoleAsync(target, roleName);
    }

    private async Task<(ApplicationUser? Target, IdentityResult? Error)> ValidateAsync(
        ClaimsPrincipal actingUser, string targetUserId, string roleName)
    {
        if (actingUser.Identity?.IsAuthenticated != true)
            return (null, Fail("You must be signed in."));

        string? actorId = _users.GetUserId(actingUser);
        ApplicationUser? actor = actorId is null ? null : await _users.FindByIdAsync(actorId);

        if (actor is null || !actingUser.IsInRole(ApplicationRoles.Admin)
            || !await _users.IsInRoleAsync(actor, ApplicationRoles.Admin))
            return (null, Fail("Only admins can change roles."));

        if (roleName != ApplicationRoles.Admin)
            return (null, Fail("That role is not available."));

        if (string.IsNullOrWhiteSpace(targetUserId))
            return (null, Fail("Please select a user."));

        ApplicationUser? target = await _users.FindByIdAsync(targetUserId);
        if (target is null)
            return (null, Fail("That user does not exist."));

        return (target, null);
    }

    private static IdentityResult Fail(string message) =>
        IdentityResult.Failed(new IdentityError { Description = message });
}
