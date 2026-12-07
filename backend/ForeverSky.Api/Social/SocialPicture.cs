using System.Text.Json;

namespace ForeverSky.Api.Social;

public record SocialPicture(string Design, string Photo, string Kicker, string Title, string Accent, string Body, string? Colour = null)
{
    public const int FieldChars = 120;
    public const int StoryChars = 120;
    public const int BeatChars = 80;
    public const string FallbackDesign = "photoCard";
    public static readonly string[] Designs = ["photoTitle", "photoCard", "pov", "poll", "quote", "follow"];
    public static readonly string[] Photos = ["three-chains", "wrist-bowl", "wrist-stripes", "leather-patch", "snip", "my-welder", "my-kit"];
    public const string LibraryPrefix = "lib:";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string LibraryName(Guid id) => $"{LibraryPrefix}{id}";

    public static bool IsLibrary(string name) => name.StartsWith(LibraryPrefix, StringComparison.Ordinal) && Guid.TryParse(name[LibraryPrefix.Length..], out _);

    public static SocialPicture Safe(SocialPicture? picture, ICollection<string> used) => Safe(picture, used, []);

    public static SocialPicture Safe(SocialPicture? picture, ICollection<string> used, IReadOnlyList<string> library)
    {
        string Field(string? s) => SocialWriter.Cut((s ?? "").Trim(), FieldChars);
        var design = picture?.Design is { } d && Designs.Contains(d) ? d : FallbackDesign;
        var photo = picture?.Photo is { } f && (Photos.Contains(f) || library.Contains(f)) ? f : library.Concat(Photos).FirstOrDefault(p => !used.Contains(p)) ?? Photos[0];
        var colour = picture?.Colour is { } c && SocialCards.Colours.Contains(c) ? c : null;
        return new SocialPicture(design, photo, Field(picture?.Kicker), Field(picture?.Title), Field(picture?.Accent), Field(picture?.Body), colour);
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static SocialPicture? FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<SocialPicture>(json, Json); }
        catch (JsonException) { return null; }
    }
}
