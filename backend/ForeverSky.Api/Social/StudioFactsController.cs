using FluentValidation;
using ForeverSky.Api.Audit;
using ForeverSky.Api.Security;
using ForeverSky.Domain.Social;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverSky.Api.Social;

public record StudioFactRequest(string Category, string Title, string Text);

public class StudioFactRequestValidator : AbstractValidator<StudioFactRequest>
{
    public StudioFactRequestValidator()
    {
        RuleFor(r => r.Category).Must(c => Enum.GetNames<StudioFactCategory>().Contains(c)).WithMessage("Pick a category.");
        RuleFor(r => r.Title).NotEmpty().MaximumLength(StudioFacts.TitleChars);
        RuleFor(r => r.Text).NotEmpty().MaximumLength(StudioFacts.TextChars);
    }
}

[ApiController]
[Route("api/studio-facts")]
public class StudioFactsController(StudioFacts facts, AuditLog audit) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = Permissions.StudioEdit)]
    public Task<IReadOnlyList<StudioFactResponse>> List(CancellationToken ct) => facts.ListAsync(ct);

    [HttpPost]
    [Authorize(Policy = Permissions.StudioEdit)]
    public async Task<IActionResult> Add(StudioFactRequest request, CancellationToken ct)
    {
        try
        {
            var fact = await facts.AddAsync(Enum.Parse<StudioFactCategory>(request.Category), request.Title, request.Text, ct);
            await audit.RecordAsync("Added a studio fact", fact.Title);
            return Ok(fact);
        }
        catch (SocialException ex)
        {
            return BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]> { ["facts"] = [ex.Message] }));
        }
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.StudioEdit)]
    public async Task<IActionResult> Update(Guid id, StudioFactRequest request, CancellationToken ct)
    {
        var fact = await facts.UpdateAsync(id, Enum.Parse<StudioFactCategory>(request.Category), request.Title, request.Text, ct);
        if (fact is null) return NotFound();
        await audit.RecordAsync("Changed a studio fact", fact.Title);
        return Ok(fact);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.StudioEdit)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (!await facts.DeleteAsync(id, ct)) return NotFound();
        await audit.RecordAsync("Deleted a studio fact", id.ToString());
        return NoContent();
    }
}
