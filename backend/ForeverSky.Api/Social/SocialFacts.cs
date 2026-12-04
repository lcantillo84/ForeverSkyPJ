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
        foreach (Match m in Banned().Matches(text)) lines.Add(new SocialCheck(Fix, Why(m.Value)));
        var knownLower = known.ToLowerInvariant();
        foreach (Match m in Handle().Matches(text))
            if (!knownLower.Contains(m.Value.ToLowerInvariant())) lines.Add(new SocialCheck(Fix, $"Tags {m.Value}. Only tag someone you named yourself, and only a client who said yes."));
        if ((recent ?? []).FirstOrDefault(r => Overlap(text, r.Text) >= SimilarAt) is { Text: not null } similar)
            lines.Add(new SocialCheck(Fix, $"Very similar to the post on {TimeZoneInfo.ConvertTime(similar.DueAt, StudioClock.Zone):MMM d}. Change it before approving."));
        return lines.Count == 0 ? [new SocialCheck(Ok, "Every price and number is in Studio Facts and no words need fixing.")] : [.. lines.DistinctBy(l => l.Text)];
    }

    public static double Overlap(string a, string b)
    {
        HashSet<string> x = [.. Word().Matches(a.ToLowerInvariant()).Select(m => m.Value)], y = [.. Word().Matches(b.ToLowerInvariant()).Select(m => m.Value)];
        return x.Count == 0 || y.Count == 0 ? 0 : (double)x.Intersect(y).Count() / x.Union(y).Count();
    }

    [GeneratedRegex(@"\w+")]
    private static partial Regex Word();

    public static string Why(string found)
    {
        var w = found.ToLowerInvariant();
        return w.Contains("gold") ? $"Says \"{found}\". Gold-filled is not solid gold. Say \"gold-filled\"."
            : w.StartsWith("hypo") ? $"Says \"{found}\". Never promise hypoallergenic. Name the metal instead (silver or gold-filled)."
            : w.Contains("tarnish") ? $"Says \"{found}\". Never promise it won't tarnish. Share an aftercare tip instead."
            : w.StartsWith("water") ? $"Says \"{found}\". Never promise waterproof. Share an aftercare tip instead."
            : w.Contains("free") || w.Contains("lifetime") || w.Contains("forever") ? $"Says \"{found}\". Forever Sky doesn't promise free repairs or a lifetime of wear."
            : $"Says \"{found}\". No medical or health claims about jewelry.";
    }

    [GeneratedRegex(@"\bsolid\s+gold\b|\b(real|pure)\s+gold\b|\bhypo[-\s]?allergenic\b|\b(never|won'?t|doesn'?t|will\s+not|does\s+not|not)\s+tarnish\w*|\btarnish[-\s]?(free|proof|resistant)\b|\bwater[-\s]?proof\b|\bfree\s+(lifetime\s+)?(repairs?|re-?welds?|fixes)\b|\blifetime\s+(repairs?|warranty|guarantee)\b|\blasts?\s+forever\b|\b(heals?|healing|healed|cures?|cured|curing|therapeutic|anxiety|arthritis|pain\s+relief|relieves?\s+pain|health\s+benefits?|medical|detox\w*)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Banned();

    [GeneratedRegex(@"(?<![\w@])@[A-Za-z0-9_.]*[A-Za-z0-9_]")]
    private static partial Regex Handle();

    public static IReadOnlyList<string> Flags(string draft, string known)
    {
        var flags = new List<string>();
        var checks = CheckSpots().Matches(draft).Count;
        if (checks > 0) flags.Add($"Fill in {checks} [check: …] spot{(checks == 1 ? "" : "s")} before sending.");
        var facts = known.ToLowerInvariant();
        var numbers = Number().Matches(known).Select(n => Plain(n.Value)).ToHashSet();
        foreach (Match m in Figures().Matches(draft))
        {
            var number = Plain(Number().Match(m.Value).Value);
            if (!numbers.Contains(number)) flags.Add($"\"{m.Value.Trim()}\" is not in Studio Facts.");
        }
        foreach (Match m in Promises().Matches(draft))
        {
            var word = m.Value.ToLowerInvariant();
            var stem = word.StartsWith("warrant") ? "warrant" : word.StartsWith("guarantee") ? "guarantee" : word;
            if (!facts.Contains(stem)) flags.Add($"Says \"{m.Value}\". Only promise this if Studio Facts backs it.");
        }
        return [.. flags.Distinct()];
    }

    [GeneratedRegex(@"\[check:[^\]]*\]", RegexOptions.IgnoreCase)]
    private static partial Regex CheckSpots();

    public static string Plain(string number)
    {
        var n = number.Replace(",", "");
        return n.Contains('.') ? n.TrimEnd('0').TrimEnd('.') : n;
    }

    [GeneratedRegex(@"\$\s?\d[\d,]*(\.\d+)?|\d[\d,]*(\.\d+)?\s?(%|percent|dollars|bucks|off\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Figures();

    [GeneratedRegex(@"\d[\d,]*(\.\d+)?")]
    private static partial Regex Number();

    [GeneratedRegex(@"\b(guarantee[sd]?|warrant(y|ies|ed)|lifetime)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Promises();
}
