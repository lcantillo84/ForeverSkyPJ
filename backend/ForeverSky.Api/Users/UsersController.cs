using System.Security.Claims;
using ForeverSky.Api.Audit;
using ForeverSky.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverSky.Api.Users;

[ApiController]
[Route("api/users")]
public class UsersController(UserAdminService admin, AuditLog audit) : ControllerBase
{
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    [HttpGet]
    [Authorize(Policy = Permissions.UsersManage)]
    public async Task<ActionResult<IReadOnlyList<UserSummaryResponse>>> List(CancellationToken ct) => Ok(await admin.ListAsync(ct));

    [HttpPost]
    [Authorize(Policy = Permissions.UsersManage)]
    public Task<ActionResult<PasswordLinkResponse>> Create(CreateUserRequest request) => Run(async () => { var r = await admin.CreateAsync(request); await audit.RecordAsync($"Added user as {request.Role}", r.User.Email); return r; });

    [HttpPut("{id}")]
    [Authorize(Policy = Permissions.UsersManage)]
    public Task<ActionResult<UserSummaryResponse>> Update(string id, UpdateUserRequest request) => Run(async () => { var r = await admin.UpdateAsync(id, request, CurrentUserId); await audit.RecordAsync($"Updated user: {request.Role}, {(request.IsActive ? "active" : "disabled")}", r.Email); return r; });

    [HttpPost("{id}/reset-password")]
    [Authorize(Policy = Permissions.UsersManage)]
    public Task<ActionResult<PasswordLinkResponse>> ResetPassword(string id) => Run(async () => { var r = await admin.ResetPasswordAsync(id); await audit.RecordAsync("Reset password and two-step login", r.User.Email); return r; });

    [HttpDelete("{id}")]
    [Authorize(Policy = Permissions.UsersManage)]
    public async Task<IActionResult> Delete(string id)
    {
        var result = await Run(async () => { var email = await admin.DeleteAsync(id, CurrentUserId); await audit.RecordAsync("Deleted user", email); return true; });
        return result.Result ?? NoContent();
    }

    private async Task<ActionResult<T>> Run<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (UserAdminException ex)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["user"] = [ex.Message] }));
        }
    }
}
