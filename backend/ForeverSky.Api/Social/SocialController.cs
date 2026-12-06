using ForeverSky.Api.Audit;
using ForeverSky.Api.Security;
using ForeverSky.Data;
using ForeverSky.Domain.Social;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ForeverSky.Api.Social;

public record SocialChannelsResponse(bool Configured, IReadOnlyList<BufferChannel> Channels, IReadOnlyDictionary<string, int> Waiting, IReadOnlyDictionary<string, int> Held);

[ApiController]
[Route("api/social")]
public class SocialController(AppDbContext db, Buffer buffer, AuditLog audit, TimeProvider clock) : ControllerBase
{
    public const int MaxPhotoBytes = 2 * 1024 * 1024;

    [HttpGet("channels")]
    [Authorize(Policy = Permissions.AiUse)]
    public async Task<IActionResult> Channels(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var queued = await db.SocialPosts.Where(p => p.Status == SocialPostStatus.Scheduled && p.DueAt > now).Select(p => p.BufferIds ?? "").ToListAsync(ct);
        var waiting = SocialWriter.AllChannels.ToDictionary(c => c, c => queued.Count(ids => ids.Split(';').Any(i => i.StartsWith($"{c}="))));
        var approved = await db.SocialPosts.Where(p => p.Status == SocialPostStatus.Approved).Select(p => p.Channels).ToListAsync(ct);
        var held = SocialWriter.AllChannels.ToDictionary(c => c, c => approved.Count(ch => ch.Split(',').Contains(c)));
        if (!buffer.Configured) return Ok(new SocialChannelsResponse(false, [], waiting, held));
        try { return Ok(new SocialChannelsResponse(true, await buffer.ChannelsAsync(ct), waiting, held)); }
        catch (BufferException ex) { return Problem(ex.Message, statusCode: StatusCodes.Status502BadGateway); }
    }

    [HttpPost("posts/{id:guid}/photo")]
    [Authorize(Policy = Permissions.AiUse)]
    [RequestSizeLimit(MaxPhotoBytes + 100_000)]
    public async Task<IActionResult> UploadPhoto(Guid id, IFormFile file, [FromForm] string? consent, CancellationToken ct)
    {
        var post = await db.SocialPosts.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (post is null) return NotFound();
        if (post.Status != SocialPostStatus.Draft) return Invalid("Only a draft can change its photo.");
        if (!Enum.GetNames<PhotoConsent>().Contains(consent) || !Enum.TryParse<PhotoConsent>(consent, false, out var choice))
            return Invalid("Say what's in the photo: \"Product only\" or \"Client - I have their OK\".", "consent");
        if (file.Length == 0 || file.Length > MaxPhotoBytes) return Invalid("Choose a photo under 2 MB.");
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        var bytes = stream.ToArray();
        if (ImageType(bytes) is not { } type) return Invalid("Choose a JPEG, PNG or WebP photo.");

        if (post.PhotoId is { } old) db.SocialPhotos.RemoveRange(db.SocialPhotos.Where(p => p.Id == old));
        var photo = new SocialPhoto { Id = Guid.NewGuid(), ContentType = type, Consent = choice, Bytes = bytes, CreatedAt = clock.GetUtcNow() };
        db.SocialPhotos.Add(photo);
        post.PhotoId = photo.Id;
        post.UpdatedAt = photo.CreatedAt;
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync("Added social post photo", $"{id} ({bytes.Length / 1024} KB, {choice})");
        return Ok(new { photoId = photo.Id, consent = choice.ToString() });
    }

    [HttpGet("photos/{id:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> Photo(Guid id, CancellationToken ct)
    {
        var photo = await db.SocialPhotos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        if (photo is null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=86400";
        return File(photo.Bytes, photo.ContentType);
    }

    public static string? ImageType(byte[] b) => b switch
    {
        [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, ..] => "image/png",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] => "image/webp",
        _ => null,
    };

    private BadRequestObjectResult Invalid(string message, string field = "file") =>
        BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]> { [field] = [message] }));
}
