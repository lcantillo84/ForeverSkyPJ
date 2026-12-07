using ForeverSky.Api.Audit;
using ForeverSky.Api.Security;
using ForeverSky.Data;
using ForeverSky.Domain.Social;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ForeverSky.Api.Social;

public record SocialLibraryPhotoResponse(Guid Id, string Name, string Note, string Consent, DateTimeOffset CreatedAt);

[ApiController]
[Route("api/social/library")]
public class SocialLibraryController(AppDbContext db, AuditLog audit, TimeProvider clock) : ControllerBase
{
    public const int NoteChars = 80;
    public const int MaxListed = 200;

    [HttpGet]
    [Authorize(Policy = Permissions.AiUse)]
    public async Task<IReadOnlyList<SocialLibraryPhotoResponse>> List(CancellationToken ct)
    {
        var photos = await db.SocialLibraryPhotos.AsNoTracking().OrderByDescending(p => p.CreatedAt).Take(MaxListed)
            .Select(p => new { p.Id, p.Note, p.Consent, p.CreatedAt }).ToListAsync(ct);
        return [.. photos.Select(p => new SocialLibraryPhotoResponse(p.Id, SocialPicture.LibraryName(p.Id), p.Note, p.Consent.ToString(), p.CreatedAt))];
    }

    [HttpPost]
    [Authorize(Policy = Permissions.AiUse)]
    [RequestSizeLimit(SocialController.MaxPhotoBytes + 100_000)]
    public async Task<IActionResult> Add(IFormFile file, [FromForm] string? consent, [FromForm] string? note, CancellationToken ct)
    {
        if (!Enum.GetNames<PhotoConsent>().Contains(consent) || !Enum.TryParse<PhotoConsent>(consent, false, out var choice))
            return Invalid("Say what's in the photo: \"Product only\" or \"Client - I have their OK\".", "consent");
        var text = (note ?? "").Trim();
        if (text.Length > NoteChars) return Invalid($"Keep the note under {NoteChars} characters.", "note");
        if (file.Length == 0 || file.Length > SocialController.MaxPhotoBytes) return Invalid("Choose a photo under 2 MB.");
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        var bytes = stream.ToArray();
        if (SocialController.ImageType(bytes) is not { } type) return Invalid("Choose a JPEG, PNG or WebP photo.");

        var photo = new SocialLibraryPhoto { Id = Guid.NewGuid(), ContentType = type, Consent = choice, Note = text, Bytes = bytes, CreatedAt = clock.GetUtcNow() };
        db.SocialLibraryPhotos.Add(photo);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync("Added photo to My photos", $"{photo.Id} ({bytes.Length / 1024} KB, {choice})");
        return Ok(new SocialLibraryPhotoResponse(photo.Id, SocialPicture.LibraryName(photo.Id), photo.Note, choice.ToString(), photo.CreatedAt));
    }

    [HttpGet("{id:guid}/image")]
    [Authorize(Policy = Permissions.AiUse)]
    public async Task<IActionResult> Image(Guid id, CancellationToken ct)
    {
        var photo = await db.SocialLibraryPhotos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        if (photo is null) return NotFound();
        Response.Headers.CacheControl = "private, max-age=86400";
        return File(photo.Bytes, photo.ContentType);
    }

    private BadRequestObjectResult Invalid(string message, string field = "file") =>
        BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]> { [field] = [message] }));
}
