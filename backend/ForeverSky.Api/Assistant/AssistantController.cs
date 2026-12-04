using System.Security.Claims;
using FluentValidation;
using ForeverSky.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ForeverSky.Api.Assistant;

public record AskRequest(string Question, IReadOnlyList<HistoryItem>? History, bool Deep);

public class AskRequestValidator : AbstractValidator<AskRequest>
{
    public AskRequestValidator()
    {
        RuleFor(r => r.Question).NotEmpty().MaximumLength(2000);
        RuleFor(r => r.History).Must(h => h is null || h.Count <= 10).WithMessage("Too much history.");
    }
}

public record NoteRequest(string Question, string Answer);

public class NoteRequestValidator : AbstractValidator<NoteRequest>
{
    public NoteRequestValidator()
    {
        RuleFor(r => r.Question).NotEmpty().MaximumLength(2000);
        RuleFor(r => r.Answer).NotEmpty().MaximumLength(20000);
    }
}

[ApiController]
[Route("api/assistant")]
public class AssistantController(AssistantService assistant) : ControllerBase
{
    [HttpPost("ask")]
    [Authorize(Policy = Permissions.AiUse)]
    [EnableRateLimiting(SecurityExtensions.AssistantRateLimit)]
    public async Task<ActionResult<AskResponse>> Ask(AskRequest request, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var permissions = Permissions.ForRoles(User.FindAll(ClaimTypes.Role).Select(c => c.Value));
        try
        {
            return await assistant.AskAsync(userId, permissions, request.Question.Trim(), request.History ?? [], request.Deep, ct);
        }
        catch (AssistantUnavailableException ex)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["assistant"] = [ex.Message] }));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["assistant"] = ["That took too long. Try a simpler question."] }));
        }
    }

    [HttpPost("note")]
    [Authorize(Policy = Permissions.AiUse)]
    [EnableRateLimiting(SecurityExtensions.AssistantRateLimit)]
    public async Task<ActionResult<NoteDraft>> Note(NoteRequest request, CancellationToken ct)
    {
        try
        {
            return await assistant.NoteDraftAsync(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty, request.Question, request.Answer, ct) is { } note
                ? note
                : Problem("Nothing in this answer is worth saving.");
        }
        catch (AssistantUnavailableException ex)
        {
            return Problem(ex.Message);
        }
    }

    [HttpGet("usage")]
    [Authorize(Policy = Permissions.AiUse)]
    public async Task<ActionResult<object>> Usage(CancellationToken ct) =>
        new { SpentUsd = await assistant.SpentThisMonthAsync(ct), CapUsd = assistant.MonthlyCapUsd };

    private BadRequestObjectResult Problem(string message) =>
        BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]> { ["assistant"] = [message] }));
}
