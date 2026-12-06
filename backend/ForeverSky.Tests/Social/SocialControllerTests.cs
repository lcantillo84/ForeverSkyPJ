using System.Reflection;
using ForeverSky.Api.Audit;
using ForeverSky.Api.Social;
using ForeverSky.Data;
using ForeverSky.Domain.Social;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Buffer = ForeverSky.Api.Social.Buffer;

namespace ForeverSky.Tests.Social;

public class SocialControllerTests
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private SocialController Controller() =>
        new(_db, new Buffer(new HttpClient(), Options.Create(new BufferOptions())), new AuditLog(_db, new HttpContextAccessor(), TimeProvider.System), TimeProvider.System)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

    private static FormFile File(byte[] bytes, string type = "image/jpeg") =>
        new(new MemoryStream(bytes), 0, bytes.Length, "file", "photo") { Headers = new HeaderDictionary(), ContentType = type };

    private async Task<SocialPost> AddPost(SocialPostStatus status = SocialPostStatus.Draft)
    {
        var post = new SocialPost { Id = Guid.NewGuid(), Channels = "tiktok", Status = status };
        _db.SocialPosts.Add(post);
        await _db.SaveChangesAsync();
        return post;
    }

    [Fact]
    public async Task Channels_are_empty_and_not_configured_without_a_key()
    {
        var result = Assert.IsType<OkObjectResult>(await Controller().Channels(default));

        var body = Assert.IsType<SocialChannelsResponse>(result.Value);
        Assert.False(body.Configured);
        Assert.Empty(body.Channels);
    }

    [Fact]
    public async Task Waiting_counts_scheduled_future_posts_per_channel_without_buffer()
    {
        var now = DateTimeOffset.UtcNow;
        _db.SocialPosts.AddRange(
            new SocialPost { Id = Guid.NewGuid(), Channels = "tiktok,facebook", Status = SocialPostStatus.Scheduled, DueAt = now.AddDays(1), BufferIds = "tiktok=b1;facebook=b2" },
            new SocialPost { Id = Guid.NewGuid(), Channels = "instagram,facebook", Status = SocialPostStatus.Scheduled, DueAt = now.AddDays(2), BufferIds = "facebook=b3" },
            new SocialPost { Id = Guid.NewGuid(), Channels = "tiktok", Status = SocialPostStatus.Scheduled, DueAt = now.AddHours(-1), BufferIds = "tiktok=b4" },
            new SocialPost { Id = Guid.NewGuid(), Channels = "tiktok", Status = SocialPostStatus.Draft, DueAt = now.AddDays(1) });
        await _db.SaveChangesAsync();

        var body = Assert.IsType<SocialChannelsResponse>(Assert.IsType<OkObjectResult>(await Controller().Channels(default)).Value);

        Assert.Equal(new Dictionary<string, int> { ["tiktok"] = 1, ["instagram"] = 0, ["facebook"] = 2 }, body.Waiting);
    }

    [Fact]
    public async Task Held_counts_approved_posts_still_waiting_in_the_app_per_channel()
    {
        _db.SocialPosts.AddRange(
            new SocialPost { Id = Guid.NewGuid(), Channels = "instagram,facebook", Status = SocialPostStatus.Approved, DueAt = DateTimeOffset.UtcNow.AddDays(3) },
            new SocialPost { Id = Guid.NewGuid(), Channels = "facebook", Status = SocialPostStatus.Approved, DueAt = DateTimeOffset.UtcNow.AddDays(4) },
            new SocialPost { Id = Guid.NewGuid(), Channels = "tiktok", Status = SocialPostStatus.Draft, DueAt = DateTimeOffset.UtcNow.AddDays(1) });
        await _db.SaveChangesAsync();

        var body = Assert.IsType<SocialChannelsResponse>(Assert.IsType<OkObjectResult>(await Controller().Channels(default)).Value);

        Assert.Equal(new Dictionary<string, int> { ["instagram"] = 1, ["tiktok"] = 0, ["facebook"] = 2 }, body.Held);
    }

    [Fact]
    public async Task Upload_saves_the_photo_links_it_to_the_post_and_audits()
    {
        var post = await AddPost();

        Assert.IsType<OkObjectResult>(await Controller().UploadPhoto(post.Id, File(Jpeg), "Product", default));

        var photo = await _db.SocialPhotos.SingleAsync();
        Assert.Equal("image/jpeg", photo.ContentType);
        Assert.Equal(PhotoConsent.Product, photo.Consent);
        Assert.Equal(photo.Id, (await _db.SocialPosts.SingleAsync()).PhotoId);
        Assert.Single(_db.AuditLog);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Maybe")]
    [InlineData("product")]
    [InlineData("7")]
    [InlineData("1")]
    public async Task Upload_refuses_a_photo_without_a_consent_choice(string? consent)
    {
        var post = await AddPost();

        var result = Assert.IsType<BadRequestObjectResult>(await Controller().UploadPhoto(post.Id, File(Jpeg), consent, default));

        Assert.Contains("consent", Assert.IsType<ValidationProblemDetails>(result.Value).Errors.Keys);
        Assert.Empty(_db.SocialPhotos);
        Assert.Null((await _db.SocialPosts.SingleAsync()).PhotoId);
    }

    [Fact]
    public async Task Upload_keeps_the_client_ok_choice()
    {
        var post = await AddPost();

        Assert.IsType<OkObjectResult>(await Controller().UploadPhoto(post.Id, File(Jpeg), "ClientOk", default));

        Assert.Equal(PhotoConsent.ClientOk, (await _db.SocialPhotos.SingleAsync()).Consent);
        Assert.Contains("ClientOk", (await _db.AuditLog.SingleAsync()).Target);
    }

    [Fact]
    public async Task A_new_photo_replaces_the_old_one()
    {
        var post = await AddPost();
        await Controller().UploadPhoto(post.Id, File(Jpeg), "Product", default);

        await Controller().UploadPhoto(post.Id, File([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0], "image/png"), "Product", default);

        Assert.Equal("image/png", (await _db.SocialPhotos.SingleAsync()).ContentType);
    }

    [Theory]
    [InlineData("gif")]
    [InlineData("svg")]
    [InlineData("big")]
    [InlineData("empty")]
    public async Task Upload_refuses_a_wrong_type_or_size(string kind)
    {
        var post = await AddPost();
        var file = kind switch
        {
            "gif" => File("GIF89a..."u8.ToArray(), "image/gif"),
            "svg" => File("<svg onload=alert(1)>"u8.ToArray(), "image/jpeg"),
            "big" => File([.. Jpeg, .. new byte[SocialController.MaxPhotoBytes]]),
            _ => File([]),
        };

        Assert.IsType<BadRequestObjectResult>(await Controller().UploadPhoto(post.Id, file, "Product", default));
        Assert.Empty(_db.SocialPhotos);
    }

    [Fact]
    public async Task Upload_refuses_a_post_that_is_already_scheduled()
    {
        var post = await AddPost(SocialPostStatus.Scheduled);

        Assert.IsType<BadRequestObjectResult>(await Controller().UploadPhoto(post.Id, File(Jpeg), "Product", default));
    }

    [Fact]
    public async Task Upload_to_an_unknown_post_is_not_found()
    {
        Assert.IsType<NotFoundResult>(await Controller().UploadPhoto(Guid.NewGuid(), File(Jpeg), "Product", default));
    }

    [Fact]
    public async Task Photo_is_served_to_anyone_with_its_type_and_cache_header()
    {
        var id = Guid.NewGuid();
        _db.SocialPhotos.Add(new SocialPhoto { Id = id, ContentType = "image/webp", Bytes = [1, 2, 3] });
        await _db.SaveChangesAsync();
        var controller = Controller();

        var result = Assert.IsType<FileContentResult>(await controller.Photo(id, default));

        Assert.Equal("image/webp", result.ContentType);
        Assert.Equal([1, 2, 3], result.FileContents);
        Assert.Equal("public, max-age=86400", controller.Response.Headers.CacheControl.ToString());
        Assert.NotNull(typeof(SocialController).GetMethod(nameof(SocialController.Photo))!.GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Fact]
    public async Task Unknown_photo_is_not_found()
    {
        Assert.IsType<NotFoundResult>(await Controller().Photo(Guid.NewGuid(), default));
    }
}
