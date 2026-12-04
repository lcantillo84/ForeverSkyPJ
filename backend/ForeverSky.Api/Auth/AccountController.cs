using System.Text.Encodings.Web;
using FluentValidation;
using ForeverSky.Api.Audit;
using ForeverSky.Api.Security;
using ForeverSky.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ForeverSky.Api.Auth;

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);
public record CodeRequest(string Code);
public record PasswordRequest(string Password);
public record TwoFactorStatus(bool Enabled, string? SharedKey, string? AuthenticatorUri, int RecoveryCodesLeft);
public record RecoveryCodesResponse(IReadOnlyList<string> RecoveryCodes);

public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(r => r.CurrentPassword).NotEmpty().MaximumLength(256);
        RuleFor(r => r.NewPassword).NotEmpty().MinimumLength(12).MaximumLength(256);
    }
}

public class CodeRequestValidator : AbstractValidator<CodeRequest>
{
    public CodeRequestValidator() => RuleFor(r => r.Code).NotEmpty().MaximumLength(20);
}

[ApiController]
[Route("api/account")]
public class AccountController(UserManager<AppUser> users, SignInManager<AppUser> signIn, AuditLog audit) : ControllerBase
{
    [HttpPost("password")]
    [Authorize(Policy = Permissions.SignedIn)]
    [EnableRateLimiting(SecurityExtensions.LoginRateLimit)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var user = await Current();
        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded) return Problem("password", result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)) ? "Your current password is wrong." : string.Join(" ", result.Errors.Select(e => e.Description)));
        await signIn.RefreshSignInAsync(user);
        await audit.RecordAsync("Changed own password");
        return NoContent();
    }

    [HttpGet("2fa")]
    [Authorize(Policy = Permissions.SignedIn)]
    public async Task<TwoFactorStatus> TwoFactor()
    {
        var user = await Current();
        if (await users.GetTwoFactorEnabledAsync(user)) return new TwoFactorStatus(true, null, null, await users.CountRecoveryCodesAsync(user));
        var key = await users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            await users.ResetAuthenticatorKeyAsync(user);
            key = await users.GetAuthenticatorKeyAsync(user);
        }
        var label = UrlEncoder.Default.Encode($"Just Cool It:{user.Email}");
        return new TwoFactorStatus(false, key, $"otpauth://totp/{label}?secret={key}&issuer={UrlEncoder.Default.Encode("Just Cool It")}&digits=6", 0);
    }

    [HttpPost("2fa/enable")]
    [Authorize(Policy = Permissions.SignedIn)]
    [EnableRateLimiting(SecurityExtensions.LoginRateLimit)]
    public async Task<ActionResult<RecoveryCodesResponse>> Enable(CodeRequest request)
    {
        var user = await Current();
        var code = request.Code.Replace(" ", string.Empty).Replace("-", string.Empty);
        if (!await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, code))
            return Problem("code", "That code didn't match. Check the time on your phone and try the newest code.");
        await users.SetTwoFactorEnabledAsync(user, true);
        var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 8);
        await signIn.RefreshSignInAsync(user);
        await audit.RecordAsync("Turned on two-step login");
        return new RecoveryCodesResponse([.. codes ?? []]);
    }

    [HttpPost("2fa/disable")]
    [Authorize(Policy = Permissions.SignedIn)]
    [EnableRateLimiting(SecurityExtensions.LoginRateLimit)]
    public async Task<IActionResult> Disable(PasswordRequest request)
    {
        var user = await Current();
        if (!await users.CheckPasswordAsync(user, request.Password)) return Problem("password", "Your password is wrong.");
        await users.SetTwoFactorEnabledAsync(user, false);
        await users.ResetAuthenticatorKeyAsync(user);
        await signIn.RefreshSignInAsync(user);
        await audit.RecordAsync("Turned off two-step login");
        return NoContent();
    }

    private async Task<AppUser> Current() => await users.GetUserAsync(User) ?? throw new UnauthorizedAccessException();

    private ActionResult Problem(string field, string message) =>
        ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { [field] = [message] }));
}
