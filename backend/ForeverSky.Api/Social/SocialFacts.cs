using System.Text.RegularExpressions;

namespace ForeverSky.Api.Social;

public record SocialCheck(string Kind, string Text);

public static partial class SocialFacts
{
    public const string Ok = "OK";
    public const string Fix = "Fix";
    public const string Fill = "Fill";
    public const double SimilarAt = 0.6;

    public static IReadOnlyList<SocialCheck> Check(string text, string known, IReadOnlyList<(DateTimeOffset DueAt, string Text)>? recent = null)
    {
        var lines = Flags(text, known).Select(f => f.StartsWith("Fill in") ? new SocialCheck(Fill, f.Replace("before sending", "before you approve")) : new SocialCheck(Fix, f)).ToList();
        foreach (Match m in Banned().Matches(text))
        {
            var word = m.Value.ToLowerInvariant();
            lines.Add(new SocialCheck(Fix, word.StartsWith("insulat") ? $"Says \"{m.Value}\". Heat Armor reflects heat; it is not insulation. Say \"reflects heat\" instead."
                : word.StartsWith('r') ? $"Says \"{m.Value}\". Heat Armor has no R-value. Talk about reflecting heat instead."
                : $"Says \"{m.Value}\". Never promise savings."));
        }
        if ((recent ?? []).FirstOrDefault(r => Overlap(text, r.Text) >= SimilarAt) is { Text: not null } similar)
            lines.Add(new SocialCheck(Fix, $"Very similar to the post on {TimeZoneInfo.ConvertTime(similar.DueAt, StudioClock.Zone):MMM d}. Change it before approving."));
        return lines.Count == 0 ? [new SocialCheck(Ok, "Every number is in the library and no words need fixing.")] : [.. lines.DistinctBy(l => l.Text)];
    }

    public static double Overlap(string a, string b)
    {
        HashSet<string> x = [.. Word().Matches(a.ToLowerInvariant()).Select(m => m.Value)], y = [.. Word().Matches(b.ToLowerInvariant()).Select(m => m.Value)];
        return x.Count == 0 || y.Count == 0 ? 0 : (double)x.Intersect(y).Count() / x.Union(y).Count();
    }

    [GeneratedRegex(@"\w+")]
    private static partial Regex Word();

    [GeneratedRegex(@"\binsulat\w*|\bR[-\s]?values?\b|\bguarantee\w*\s+(\w+\s+)?savings?\b", RegexOptions.IgnoreCase)]
    private static partial Regex Banned();

    public static IReadOnlyList<string> Flags(string draft, string known)
    {
        var flags = new List<string>();
        var checks = CheckSpots().Matches(draft).Count;
        if (checks > 0) flags.Add($"Fill in {checks} [check: …] spot{(checks == 1 ? "" : "s")} before sending.");
        var facts = known.ToLowerInvariant();
        foreach (Match m in Figures().Matches(draft))
        {
            var number = Number().Match(m.Value).Value;
            if (!facts.Contains(number)) flags.Add($"\"{m.Value.Trim()}\" is not in your notes or the library.");
        }
        foreach (Match m in Promises().Matches(draft))
        {
            var word = m.Value.ToLowerInvariant();
            var stem = word.StartsWith("warrant") ? "warrant" : word.StartsWith("guarantee") ? "guarantee" : word;
            if (!facts.Contains(stem)) flags.Add($"Says \"{m.Value}\". Only promise this if the library backs it.");
        }
        return [.. flags.Distinct()];
    }

    [GeneratedRegex(@"\[check:[^\]]*\]", RegexOptions.IgnoreCase)]
    private static partial Regex CheckSpots();

    [GeneratedRegex(@"\$\s?\d[\d,]*(\.\d+)?|\d[\d,]*(\.\d+)?\s?(%|percent|°\s?F?|degrees)", RegexOptions.IgnoreCase)]
    private static partial Regex Figures();

    [GeneratedRegex(@"\d[\d,]*(\.\d+)?")]
    private static partial Regex Number();

    [GeneratedRegex(@"\b(guarantee[sd]?|warrant(y|ies|ed)|lifetime|2x|twice as long|double)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Promises();
}
