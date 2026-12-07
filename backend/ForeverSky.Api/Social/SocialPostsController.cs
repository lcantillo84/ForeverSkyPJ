using System.Security.Claims;
using FluentValidation;
using ForeverSky.Api.Assistant;
using ForeverSky.Api.Audit;
using ForeverSky.Api.Security;
using ForeverSky.Domain.Social;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ForeverSky.Api.Social;

public record SocialIdeaRequest(string Text);
public record SocialPlanRequest(DateOnly Week, int? Count = null, bool? Story = null);
public record SocialWeekRequest(DateOnly Week);
public record SocialOwnPostRequest(string Text, DateTimeOffset DueAt, IReadOnlyList<string> Channels, string? PhotoIdea);
public record SocialReviseRequest(string Instruction);
public record SocialVersionRequest(string Text);
public record SocialScheduleRequest(DateTimeOffset DueAt, IReadOnlyList<string> Channels);
public record SocialRejectRequest(string Reason);
public record SocialMoveRequest(DateTimeOffset DueAt);

public class SocialPlanRequestValidator : AbstractValidator<SocialPlanRequest>
{
    public SocialPlanRequestValidator() =>
        RuleFor(r => r.Count).Must(c => c is null || SocialWriter.PerWeek.Contains(c.Value)).WithMessage("Pick 5, 7 or 14 posts a week.");
}

public class SocialOwnPostRequestValidator : AbstractValidator<SocialOwnPostRequest>
{
    public SocialOwnPostRequestValidator()
    {
        RuleFor(r => r.Text).NotEmpty().MaximumLength(SocialWriter.TextChars);
        RuleFor(r => r.DueAt).NotEmpty();
        RuleFor(r => r.Channels).NotEmpty().Must(c => c.All(SocialWriter.AllChannels.Contains)).WithMessage("Pick Instagram, TikTok or Facebook.");
        RuleFor(r => r.PhotoIdea).MaximumLength(SocialWriter.PhotoIdeaChars);
    }
}

public class SocialMoveRequestValidator : AbstractValidator<SocialMoveRequest>
{
    public SocialMoveRequestValidator() => RuleFor(r => r.DueAt).NotEmpty();
}

public class SocialIdeaRequestValidator : AbstractValidator<SocialIdeaRequest>
{
    public SocialIdeaRequestValidator() => RuleFor(r => r.Text).NotEmpty().MaximumLength(SocialWriter.IdeaChars);
}

public class SocialReviseRequestValidator : AbstractValidator<SocialReviseRequest>
{
    public SocialReviseRequestValidator() => RuleFor(r => r.Instruction).NotEmpty().MaximumLength(300);
}

public class SocialVersionRequestValidator : AbstractValidator<SocialVersionRequest>
{
    public SocialVersionRequestValidator()
    {
        RuleFor(r => r.Text).NotEmpty().MaximumLength(SocialWriter.TextChars);
    }
}

public class SocialRejectRequestValidator : AbstractValidator<SocialRejectRequest>
{
    public SocialRejectRequestValidator() => RuleFor(r => r.Reason).NotEmpty().MaximumLength(200);
}

public class SocialScheduleRequestValidator : AbstractValidator<SocialScheduleRequest>
{
    public SocialScheduleRequestValidator() =>
        RuleFor(r => r.Channels).NotEmpty().Must(c => c.All(SocialWriter.AllChannels.Contains)).WithMessage("Pick Instagram, TikTok or Facebook.");
}

[ApiController]
[Route("api/social")]
public class SocialPostsController(SocialWriter writer, SocialPublisher publisher, AuditLog audit) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    [HttpGet("ideas")]
    [Authorize(Policy = Permissions.AiUse)]
    public Task<IReadOnlyList<SocialIdea>> Ideas(CancellationToken ct) => writer.IdeasAsync(ct);

    [HttpPost("ideas")]
    [Authorize(Policy = Permissions.AiUse)]
    public Task<SocialIdea> AddIdea(SocialIdeaRequest request, CancellationToken ct) => writer.AddIdeaAsync(request.Text, ct);

    [HttpDelete("ideas/{id:guid}")]
    [Authorize(Policy = Permissions.AiUse)]
    public async Task<IActionResult> DeleteIdea(Guid id, CancellationToken ct) => await writer.DeleteIdeaAsync(id, ct) ? NoContent() : NotFound();

    [HttpPost("ideas/suggest")]
    [Authorize(Policy = Permissions.AiUse)]
    [EnableRateLimiting(SecurityExtensions.AssistantRateLimit)]
    public Task<IActionResult> Suggest(CancellationToken ct) => Run(async () => Ok(await writer.SuggestIdeasAsync(UserId, ct)), ct);

    [HttpPost("ideas/{id:guid}/post")]
    [Authorize(Policy = Permissions.AiUse)]
    [EnableRateLimiting(SecurityExtensions.AssistantRateLimit)]
    public Task<IActionResult> FromIdea(Guid id, CancellationToken ct) => Run(async () =>
        await writer.FromIdeaAsync(id, UserId, ct) is { } post ? await Done(post, "Sky wrote a post from an idea") : NotFound(), ct);

    [HttpGet("posts")]
    [Authorize(Policy = Permissions.AiUse)]
    public Task<IReadOnlyList<SocialPostResponse>> Posts([FromQuery] DateOnly? week, CancellationToken ct) => writer.WeekAsync(week ?? writer.Today, ct);

    [HttpGet("posts/drafts")]
    [Authorize(Policy = Permissions.AiUse)]
    public Task<IReadOnlyList<SocialPostResponse>> Drafts(CancellationToken ct) => writer.UpcomingDraftsAsync(ct);

    [HttpPost("posts/plan")]
    [Authorize(Policy = Permissions.AiUse)]
    [EnableRateLimiting(SecurityExtensions.AssistantRateLimit)]
    public Task<IActionResult> Plan(SocialPlanRequest request, CancellationToken ct) => Run(async () =>
    {
        var posts = await writer.PlanWeekAsync(request.Week, UserId, ct, request.Count ?? SocialWriter.DefaultPerWeek, request.Story == true);
        await audit.RecordAsync("Sky planned the week's posts", $"{SocialWriter.Monday(request.Week):yyyy-MM-dd}");
        return Ok(posts);
    }, ct);

    [HttpPost("posts")]
    [Authorize(Policy = Permissions.AiUse)]
    public Task<IActionResult> AddOwn(SocialOwnPostRequest request, CancellationToken ct) => Run(async () =>
        await Done(await writer.CreateOwnAsync(request.Text, request.DueAt, request.Channels, request.PhotoIdea ?? "", ct), "Added your own social post"), ct);

    [HttpPost("posts/approve-week")]
    [Authorize(Policy = Permissions.AiUse)]
    public Task<IActionResult> ApproveWeek(SocialWeekRequest request, CancellationToken ct) => Run(async () =>
    {
        var result = await publisher.ApproveWeekAsync(request.Week, ct);
        await audit.RecordAsync("Approved the week's social posts", $"{SocialWriter.Monday(request.Week):yyyy-MM-dd} approved {result.Approved}, sent {result.Sent}");
        return Ok(result);
    }, ct);

    [HttpPost("posts/pictures")]
    [Authorize(Policy = Permissions.AiUse)]
    public async Task<IReadOnlyList<SocialPostResponse>> FillPictures(SocialWeekRequest request, CancellationToken ct)
    {
        var filled = await writer.FillPicturesAsync(request.Week, ct);
        if (filled > 0) await audit.RecordAsync("Added word pictures to posts", $"{SocialWriter.Monday(request.Week):yyyy-MM-dd} {filled}");
        return await writer.WeekAsync(request.Week, ct);
    }

    [HttpGet("posts/{id:guid}")]
    [Authorize(Policy = Permissions.AiUse)]
    public async Task<IActionResult> Post(Guid id, CancellationToken ct) => await writer.DetailAsync(id, ct) is { } detail ? Ok(detail) : NotFound();

    [HttpPost("posts/{id:guid}/revise")]
    [Authorize(Policy = Permissions.AiUse)]
    [EnableRateLimiting(SecurityExtensions.AssistantRateLimit)]
    public Task<IActionResult> Revise(Guid id, SocialReviseRequest request, CancellationToken ct) => Run(async () =>
        await writer.ReviseAsync(id, request.Instruction, UserId, ct) is { } post ? await Done(post, "Sky rewrote a post") : NotFound(), ct);

    [HttpPost("posts/{id:guid}/versions")]
    [Authorize(Policy = Permissions.AiUse)]
    public Task<IActionResult> SaveOwn(Guid id, SocialVersionRequest request, CancellationToken ct) => Run(async () =>
        await writer.SaveOwnAsync(id, request.Text, ct) is { } post ? await Done(post, "Saved your version of a post") : NotFound(), ct);

    [HttpPost("posts/{id:guid}/undo")]
    [Authorize(Policy = Permissions.AiUse)]
    public Task<IActionResult> Undo(Guid id, CancellationToken ct) => Run(async () =>
        await writer.UndoAsync(id, ct) is { } post ? await Done(post, "Went back to an earlier version of a post") : NotFound(), ct);

    [HttpPut("posts/{id:guid}/schedule")]
    [Authorize(Policy = Permissions.AiUse)]
    public Task<IActionResult> Schedule(Guid id, SocialScheduleRequest request, CancellationToken ct) => Run(async () =>
        await writer.ScheduleAsync(id, request.DueAt, request.Channels, ct) is { } post ? await Done(post, "Changed a post's time or channels") : NotFound(), ct);

    [HttpPost("posts/{id:guid}/move")]
    [Authorize(Policy = Permissions.AiUse)]
    public Task<IActionResult> Move(Guid id, SocialMoveRequest request, CancellationToken ct) => Run(async () =>
        await publisher.MoveAsync(id, request.DueAt, ct) is { } post ? await Done(post, "Moved a post") : NotFound(), ct);

    [HttpPost("posts/{id:guid}/approve")]
    [Authorize(Policy = Permissions.AiUse)]
    public Task<IActionResult> Approve(Guid id, CancellationToken ct) => Run(async () =>
    {
        if (await publisher.ApproveAsync(id, ct) is not { } post) return NotFound();
        await audit.RecordAsync("Approved a social post for Buffer", $"{id} {string.Join(',', post.Channels)} {post.DueAt:u} {post.Status}");
        return Ok(post);
    }, ct);

    [HttpPost("posts/{id:guid}/cancel")]
    [Authorize(Policy = Permissions.AiUse)]
    public Task<IActionResult> Cancel(Guid id, CancellationToken ct) => Run(async () =>
        await publisher.CancelAsync(id, ct) is { } post ? await Done(post, "Cancelled an approved social post") : NotFound(), ct);

    [HttpPost("posts/{id:guid}/reject")]
    [Authorize(Policy = Permissions.AiUse)]
    [EnableRateLimiting(SecurityExtensions.AssistantRateLimit)]
    public Task<IActionResult> Reject(Guid id, SocialRejectRequest request, CancellationToken ct) => Run(async () =>
    {
        if (await writer.RejectAsync(id, request.Reason, UserId, ct) is not { } post) return NotFound();
        await audit.RecordAsync("Rejected a social post", id.ToString());
        return await Done(post, "Sky wrote a replacement post");
    }, ct);

    [HttpGet("posted")]
    [Authorize(Policy = Permissions.AiUse)]
    public Task<SocialPostedResponse> Posted(CancellationToken ct) => publisher.PostedAsync(ct);

    private async Task<IActionResult> Done(SocialPostResponse post, string action)
    {
        await audit.RecordAsync(action, post.Id.ToString());
        return Ok(post);
    }

    private async Task<IActionResult> Run(Func<Task<IActionResult>> action, CancellationToken ct)
    {
        try { return await action(); }
        catch (Exception ex) when (ex is AssistantUnavailableException or SocialException or BufferException) { return Invalid(ex.Message); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return Invalid("Sky took too long. Try again."); }
    }

    private BadRequestObjectResult Invalid(string message) =>
        BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]> { ["social"] = [message] }));
}
