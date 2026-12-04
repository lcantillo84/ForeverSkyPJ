using ForeverSky.Data;
using ForeverSky.Domain.Social;
using Microsoft.EntityFrameworkCore;

namespace ForeverSky.Api.Social;

public record StudioFactHit(string Source, string Text);

public class StudioFacts(AppDbContext db)
{
    public const int Max = 20;

    public virtual async Task<IReadOnlyList<StudioFactHit>> SearchAsync(string question, CancellationToken ct) =>
        await db.Set<StudioFact>().AsNoTracking().OrderBy(f => f.Title).Take(Max)
            .Select(f => new StudioFactHit(f.Title, f.Text)).ToListAsync(ct);
}
