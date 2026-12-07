using System.Globalization;
using System.Text.RegularExpressions;

namespace ForeverSky.Api.Social;

public static partial class SocialCards
{
    public const string Design = "quote";
    public const string Foot = "DELRAY BEACH ✦ BOCA RATON";
    public const int MinWords = 3;
    public const int MaxWords = 12;
    public const int SameWeekWeight = 10;
    public static readonly string[] Colours = ["cream", "sage", "blush", "gold", "white", "ink"];
    private static readonly string[] Asks = ["book", "send", "message", "dm", "tell", "comment", "vote", "follow", "click", "tap", "link", "want", "ready", "reach", "ask", "grab", "shop"];

    public static IReadOnlyList<string> Lines(string text)
    {
        var clean = Placeholder().Replace(text, " ");
        clean = Url().Replace(clean, " ");
        clean = Hashtag().Replace(clean, " ");
        clean = new string([.. clean.Select(c => Keep(c) ? c : '\n')]);
        return [.. Sentence().Split(clean)
            .Select(s => Spaces().Replace(s, " ").Trim().Trim(':', ';', ',', '-', '–', '—').Trim())
            .Where(Fits)];
    }

    public static string Key(string text) =>
        Spaces().Replace(new string([.. text.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : ' ')]), " ").Trim();

    public static bool Repeats(string line, IEnumerable<string> used)
    {
        var key = Key(line);
        return used.Select(Key).Where(u => u.Length > 0).Any(u => u == key || Inside(u, key) || Inside(key, u));
    }

    public static IEnumerable<string> Words(SocialPicture picture) =>
        new[] { picture.Title, picture.Accent, picture.Body }.Where(w => !string.IsNullOrWhiteSpace(w));

    public static SocialPicture? Card(string text, IReadOnlyCollection<SocialPicture> near, IReadOnlyCollection<SocialPicture> week)
    {
        var used = near.Concat(week).SelectMany(Words).ToList();
        var line = Lines(text).FirstOrDefault(l => !Repeats(l, used));
        return line is null ? null : new SocialPicture(Design, "", Foot, "", "", line, Colour(near, week));
    }

    public static string Colour(IReadOnlyCollection<SocialPicture> near, IReadOnlyCollection<SocialPicture> week)
    {
        int Count(IEnumerable<SocialPicture> list, string c) => list.Count(p => p.Colour == c);
        return Colours.OrderBy(c => Count(week, c) * SameWeekWeight + Count(near, c)).First();
    }

    private static bool Inside(string shorter, string longer) =>
        shorter.Split(' ').Length >= MinWords && $" {longer} ".Contains($" {shorter} ", StringComparison.Ordinal);

    private static bool Fits(string line)
    {
        var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length is >= MinWords and <= MaxWords && !Asks.Contains(Key(words[0]));
    }

    private static bool Keep(char c) =>
        !char.IsSurrogate(c) && c != '️' && c != '‍' && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.OtherSymbol;

    [GeneratedRegex(@"\[check:[^\]]*\]", RegexOptions.IgnoreCase)]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex Url();

    [GeneratedRegex(@"#\w+")]
    private static partial Regex Hashtag();

    [GeneratedRegex(@"(?<=[.!?…])\s+|\n+")]
    private static partial Regex Sentence();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
