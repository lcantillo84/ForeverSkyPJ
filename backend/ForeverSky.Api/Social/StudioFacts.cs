using ForeverSky.Data;
using ForeverSky.Domain.Social;
using Microsoft.EntityFrameworkCore;

namespace ForeverSky.Api.Social;

public record StudioFactHit(string Source, string Text);
public record StudioFactResponse(Guid Id, string Category, string Title, string Text, DateTimeOffset UpdatedAt);

public class StudioFacts(AppDbContext db, TimeProvider clock)
{
    public const int Max = 60;
    public const int TitleChars = 200;
    public const int TextChars = 4000;

    public virtual async Task<IReadOnlyList<StudioFactHit>> SearchAsync(string question, CancellationToken ct) =>
        [.. (await db.StudioFacts.AsNoTracking().ToListAsync(ct))
            .Where(f => f.Category != StudioFactCategory.Examples)
            .OrderBy(f => f.Category).ThenBy(f => f.Title).Take(Max)
            .Select(f => new StudioFactHit($"{Label(f.Category)} · {f.Title}", f.Text))];

    public virtual async Task<IReadOnlyList<StudioFactHit>> ExamplesAsync(CancellationToken ct) =>
        [.. (await db.StudioFacts.AsNoTracking().Where(f => f.Category == StudioFactCategory.Examples).ToListAsync(ct))
            .OrderBy(f => f.Title).Take(Max).Select(f => new StudioFactHit(f.Title, f.Text))];

    public async Task<IReadOnlyList<StudioFactResponse>> ListAsync(CancellationToken ct) =>
        [.. (await db.StudioFacts.AsNoTracking().ToListAsync(ct)).OrderBy(f => f.Category).ThenBy(f => f.Title).Select(Response)];

    public async Task<StudioFactResponse> AddAsync(StudioFactCategory category, string title, string text, CancellationToken ct)
    {
        if (await db.StudioFacts.CountAsync(ct) >= Max) throw new SocialException($"Studio Facts holds at most {Max} facts. Merge or delete some first.");
        var fact = new StudioFact { Id = Guid.NewGuid(), Category = category, Title = title.Trim(), Text = text.Trim(), UpdatedAt = clock.GetUtcNow() };
        db.StudioFacts.Add(fact);
        await db.SaveChangesAsync(ct);
        return Response(fact);
    }

    public async Task<StudioFactResponse?> UpdateAsync(Guid id, StudioFactCategory category, string title, string text, CancellationToken ct)
    {
        var fact = await db.StudioFacts.FirstOrDefaultAsync(f => f.Id == id, ct);
        if (fact is null) return null;
        fact.Category = category;
        fact.Title = title.Trim();
        fact.Text = text.Trim();
        fact.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return Response(fact);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct)
    {
        var fact = await db.StudioFacts.FirstOrDefaultAsync(f => f.Id == id, ct);
        if (fact is null) return false;
        db.StudioFacts.Remove(fact);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public static string Label(StudioFactCategory c) => c switch
    {
        StudioFactCategory.GiftCards => "Gift cards",
        StudioFactCategory.Examples => "Post examples",
        _ => c.ToString(),
    };

    private static StudioFactResponse Response(StudioFact f) => new(f.Id, f.Category.ToString(), f.Title, f.Text, f.UpdatedAt);
}
