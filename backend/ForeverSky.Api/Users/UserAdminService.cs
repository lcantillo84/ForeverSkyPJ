using ForeverSky.Api.Security;
using ForeverSky.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ForeverSky.Api.Users;

public class UserAdminException(string message) : Exception(message);

public class UserAdminService(UserManager<AppUser> users, IOptions<SecurityOptions> security, TimeProvider clock)
{
    public static readonly TimeSpan LinkLifetime = TimeSpan.FromHours(24);

    public async Task<IReadOnlyList<UserSummaryResponse>> ListAsync(CancellationToken ct)
    {
        var all = await users.Users.AsNoTracking().OrderBy(u => u.Email).ToListAsync(ct);
        var result = new List<UserSummaryResponse>(all.Count);
        foreach (var user in all) result.Add(await SummaryAsync(user));
        return result;
    }

    public async Task<PasswordLinkResponse> CreateAsync(CreateUserRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await users.FindByEmailAsync(email) is not null) throw new UserAdminException("A user with that email already exists.");

        var user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = request.DisplayName.Trim() };
        Check(await users.CreateAsync(user));
        Check(await users.AddToRoleAsync(user, request.Role));
        return await LinkAsync(user);
    }

    public async Task<string?> EnsureOwnerAsync(string email)
    {
        email = email.Trim().ToLowerInvariant();
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = "Owner" };
            Check(await users.CreateAsync(user));
        }
        if (!await users.IsInRoleAsync(user, Roles.Owner)) Check(await users.AddToRoleAsync(user, Roles.Owner));
        return await users.HasPasswordAsync(user) ? null : (await LinkAsync(user)).Link;
    }

    public async Task<UserSummaryResponse> UpdateAsync(string id, UpdateUserRequest request, string currentUserId)
    {
        var user = await FindAsync(id);
        var roles = await users.GetRolesAsync(user);
        var losesOwner = roles.Contains(Roles.Owner) && (request.Role != Roles.Owner || !request.IsActive);
        if (id == currentUserId && !request.IsActive) throw new UserAdminException("You can't disable your own account.");
        if (losesOwner && await IsLastActiveOwnerAsync(user)) throw new UserAdminException("There must always be at least one active Owner.");

        var changesAccess = !roles.SequenceEqual([request.Role]) || user.IsActive != request.IsActive;
        user.DisplayName = request.DisplayName.Trim();
        user.IsActive = request.IsActive;
        Check(await users.UpdateAsync(user));
        if (!roles.SequenceEqual([request.Role]))
        {
            Check(await users.RemoveFromRolesAsync(user, roles));
            Check(await users.AddToRoleAsync(user, request.Role));
        }
        if (changesAccess) Check(await users.UpdateSecurityStampAsync(user));
        return await SummaryAsync(user);
    }

    public async Task<PasswordLinkResponse> ResetPasswordAsync(string id)
    {
        var user = await FindAsync(id);
        if (await users.HasPasswordAsync(user)) Check(await users.RemovePasswordAsync(user));
        Check(await users.SetTwoFactorEnabledAsync(user, false));
        Check(await users.ResetAuthenticatorKeyAsync(user));
        Check(await users.UpdateSecurityStampAsync(user));
        return await LinkAsync(user);
    }

    public async Task<string> DeleteAsync(string id, string currentUserId)
    {
        if (id == currentUserId) throw new UserAdminException("You can't delete your own account.");
        var user = await FindAsync(id);
        if (await users.IsInRoleAsync(user, Roles.Owner) && await IsLastActiveOwnerAsync(user)) throw new UserAdminException("There must always be at least one active Owner.");
        Check(await users.DeleteAsync(user));
        return user.Email ?? string.Empty;
    }

    private async Task<bool> IsLastActiveOwnerAsync(AppUser user) =>
        user.IsActive && (await users.GetUsersInRoleAsync(Roles.Owner)).Count(u => u.IsActive) <= 1;

    private async Task<PasswordLinkResponse> LinkAsync(AppUser user)
    {
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var site = security.Value.AllowedOrigins.FirstOrDefault()?.TrimEnd('/') ?? string.Empty;
        var link = $"{site}/set-password?u={Uri.EscapeDataString(user.Id)}&t={Uri.EscapeDataString(token)}";
        return new PasswordLinkResponse(await SummaryAsync(user), link, clock.GetUtcNow().Add(LinkLifetime));
    }

    private async Task<AppUser> FindAsync(string id) =>
        await users.FindByIdAsync(id) ?? throw new KeyNotFoundException();

    private async Task<UserSummaryResponse> SummaryAsync(AppUser user) =>
        new(user.Id, user.Email ?? string.Empty, user.DisplayName, [.. (await users.GetRolesAsync(user)).Order()], user.IsActive, await users.HasPasswordAsync(user));

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded) throw new UserAdminException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}
