using ForeverSky.Api.Audit;
using ForeverSky.Api.Security;
using ForeverSky.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ForeverSky.Api.Auth;

[ApiController]
[Route("api/auth")]
public class AuthController(SignInManager<AppUser> signInManager, UserManager<AppUser> userManager, AuditLog audit) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityExtensions.LoginRateLimit)]
    public async Task<ActionResult<LoginResult>> Login(LoginRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null || !user.IsActive)
        {
            await audit.RecordAsync("Failed sign-in", "unknown or disabled account", request.Email);
            return Unauthorized();
        }

        var result = await signInManager.PasswordSignInAsync(user, request.Password, isPersistent: false, lockoutOnFailure: true);
        return await FinishAsync(user, result, "password");
    }

    [HttpPost("login-2fa")]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityExtensions.LoginRateLimit)]
    public async Task<ActionResult<LoginResult>> LoginTwoFactor(TwoFactorLoginRequest request)
    {
        var user = await signInManager.GetTwoFactorAuthenticationUserAsync();
        if (user is null || !user.IsActive) return Unauthorized();
        var code = request.IsRecoveryCode ? request.Code.Trim() : request.Code.Replace(" ", string.Empty);
        var result = request.IsRecoveryCode
            ? await signInManager.TwoFactorRecoveryCodeSignInAsync(code)
            : await signInManager.TwoFactorAuthenticatorSignInAsync(code, isPersistent: false, rememberClient: false);
        return await FinishAsync(user, result, request.IsRecoveryCode ? "recovery code" : "two-step code");
    }

    private async Task<ActionResult<LoginResult>> FinishAsync(AppUser user, Microsoft.AspNetCore.Identity.SignInResult result, string method)
    {
        var email = user.Email ?? string.Empty;
        if (result.IsLockedOut)
        {
            await audit.RecordAsync("Account locked after failed sign-ins", email, email);
            return StatusCode(StatusCodes.Status423Locked);
        }
        if (result.RequiresTwoFactor) return new LoginResult(null, true);
        if (!result.Succeeded)
        {
            await audit.RecordAsync("Failed sign-in", $"wrong {method}", email);
            return Unauthorized();
        }
        await audit.RecordAsync("Signed in", method, email);
        return new LoginResult(await BuildMeAsync(user), false);
    }

    [HttpPost("set-password")]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityExtensions.LoginRateLimit)]
    public async Task<IActionResult> SetPassword(SetPasswordRequest request)
    {
        var user = await userManager.FindByIdAsync(request.UserId);
        if (user is null || !user.IsActive || await userManager.HasPasswordAsync(user))
        {
            return LinkExpired();
        }

        var result = await userManager.ResetPasswordAsync(user, request.Token, request.Password);
        if (result.Succeeded)
        {
            await audit.RecordAsync("Set password from link", user.Email ?? string.Empty, user.Email);
            return NoContent();
        }
        return result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken))
            ? LinkExpired()
            : ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["password"] = [.. result.Errors.Select(e => e.Description)] }));
    }

    private ActionResult LinkExpired() =>
        ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["link"] = ["This link has expired or was already used. Ask the Owner for a new one."] }));

    [HttpPost("logout")]
    [Authorize(Policy = Permissions.SignedIn)]
    public async Task<IActionResult> Logout()
    {
        await audit.RecordAsync("Signed out");
        await signInManager.SignOutAsync();
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize(Policy = Permissions.SignedIn)]
    public async Task<ActionResult<MeResponse>> Me()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null || !user.IsActive)
        {
            await signInManager.SignOutAsync();
            return Unauthorized();
        }

        return await BuildMeAsync(user);
    }

    private async Task<MeResponse> BuildMeAsync(AppUser user)
    {
        var roles = (await userManager.GetRolesAsync(user)).Order().ToList();
        return new MeResponse(user.Email ?? string.Empty, user.DisplayName, roles, Permissions.ForRoles(roles), await userManager.GetTwoFactorEnabledAsync(user));
    }
}
