using ForeverSky.Api.Audit;
using ForeverSky.Api.Social;
using ForeverSky.Data;
using ForeverSky.Domain.Social;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ForeverSky.Tests.Social;

public class SocialLibraryControllerTests
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private SocialLibraryController Controller() =>
        new(_db, new AuditLog(_db, new HttpContextAccessor(), TimeProvider.System), TimeProvider.System)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

    private static FormFile File(byte[] bytes) =>
        new(new MemoryStream(bytes), 0, bytes.Length, "file", "photo") { Headers = new HeaderDictionary(), ContentType = "image/jpeg" };

    [Fact]
    public async Task Saves_her_photo_with_what_is_in_it_and_her_note_and_lists_the_newest_first()
    {
        var first = Assert.IsType<SocialLibraryPhotoResponse>(Assert.IsType<OkObjectResult>(await Controller().Add(File(Jpeg), "Product", "  my first gold bracelet ", default)).Value);
        await Task.Delay(5);
        var second = Assert.IsType<SocialLibraryPhotoResponse>(Assert.IsType<OkObjectResult>(await Controller().Add(File(Jpeg), "ClientOk", null, default)).Value);

        Assert.Equal("my first gold bracelet", first.Note);
        Assert.Equal($"lib:{first.Id}", first.Name);
        Assert.Equal("", second.Note);
        Assert.Equal([second.Id, first.Id], (await Controller().List(default)).Select(p => p.Id));
        var saved = await _db.SocialLibraryPhotos.SingleAsync(p => p.Id == first.Id);
        Assert.Equal((PhotoConsent.Product, "image/jpeg"), (saved.Consent, saved.ContentType));
        Assert.Equal(Jpeg, saved.Bytes);
        Assert.Contains(_db.AuditLog, a => a.Action == "Added photo to My photos");
    }

    [Theory]
    [InlineData(null, "consent")]
    [InlineData("Me", "consent")]
    [InlineData("Product", "note")]
    public async Task Refuses_a_photo_without_a_known_consent_or_with_a_long_note(string? consent, string field)
    {
        var note = field == "note" ? new string('a', SocialLibraryController.NoteChars + 1) : "";

        var result = Assert.IsType<BadRequestObjectResult>(await Controller().Add(File(Jpeg), consent, note, default));

        Assert.Contains(field, Assert.IsType<ValidationProblemDetails>(result.Value).Errors.Keys);
        Assert.Empty(_db.SocialLibraryPhotos);
    }

    [Fact]
    public async Task Refuses_a_file_that_is_not_a_photo()
    {
        Assert.IsType<BadRequestObjectResult>(await Controller().Add(File([1, 2, 3, 4]), "Product", "", default));
        Assert.Empty(_db.SocialLibraryPhotos);
    }

    [Fact]
    public async Task Serves_a_saved_photo_and_not_found_for_an_unknown_one()
    {
        var added = Assert.IsType<SocialLibraryPhotoResponse>(Assert.IsType<OkObjectResult>(await Controller().Add(File(Jpeg), "Product", "", default)).Value);

        var file = Assert.IsType<FileContentResult>(await Controller().Image(added.Id, default));

        Assert.Equal(Jpeg, file.FileContents);
        Assert.Equal("image/jpeg", file.ContentType);
        Assert.IsType<NotFoundResult>(await Controller().Image(Guid.NewGuid(), default));
    }
}
