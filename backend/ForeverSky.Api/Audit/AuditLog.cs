using System.Security.Claims;
using ForeverSky.Api.Security;
using ForeverSky.Data;
using ForeverSky.Domain.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ForeverSky.Api.Audit;

public class AuditLog(AppDbContext db, IHttpContextAccessor http, TimeProvider clock)
{
    public async Task RecordAsync(string action, string target = "", string? actor = null)
    {
        actor ??= http.HttpContext?.User.FindFirstValue(ClaimTypes.Email) ?? http.HttpContext?.User.Identity?.Name ?? "unknown";
        db.Add(new AuditEntry { At = clock.GetUtcNow(), Actor = Cut(actor, 256), Action = Cut(action, 100), Target = Cut(target, 256) });
        await db.SaveChangesAsync();
    }

    private static string Cut(string s, int max) => s.Length <= max ? s : s[..max];
}

public record AuditEntryResponse(DateTimeOffset At, string Actor, string Action, string Target);

[ApiController]
[Route("api/audit")]
public class AuditController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = Permissions.UsersManage)]
    public async Task<IReadOnlyList<AuditEntryResponse>> List(CancellationToken ct) =>
        await db.Set<AuditEntry>().OrderByDescending(a => a.Id).Take(100)
            .Select(a => new AuditEntryResponse(a.At, a.Actor, a.Action, a.Target)).ToListAsync(ct);
}
