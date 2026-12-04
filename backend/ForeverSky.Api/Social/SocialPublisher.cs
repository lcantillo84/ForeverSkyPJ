using ForeverSky.Api.Assistant;
using ForeverSky.Data;
using ForeverSky.Domain.Social;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ForeverSky.Api.Social;

public record SocialApproveResponse(SocialPostResponse Post, IReadOnlyList<string> Skipped);
public record SocialPostedResponse(IReadOnlyList<SocialPostResponse> Posts, Guid? BestId);

public class SocialPublisher(AppDbContext db, Buffer buffer, SocialWriter writer, IOptions<LlmOptions> llm, TimeProvider clock, ILogger<SocialPublisher> log)
{
    public const string TimerUser = "social-timer";
    public static readonly TimeSpan MinLead = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan StatsEvery = TimeSpan.FromHours(6);
    public static readonly TimeSpan StatsFor = TimeSpan.FromDays(30);
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public bool Configured => buffer.Configured && !string.IsNullOrWhiteSpace(llm.Value.ApiKey);

    public async Task<SocialApproveResponse?> ApproveAsync(Guid id, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var post = await db.SocialPosts.Include(p => p.Versions).FirstOrDefaultAsync(p => p.Id == id, ct);
            if (post is null) return null;
            if (post.Status != SocialPostStatus.Draft) throw new SocialException("Only a draft can be approved.");
            if (post.DueAt < clock.GetUtcNow() + MinLead) throw new SocialException("Pick a time at least 10 minutes from now.");
            var check = (await writer.DetailAsync(id, ct))!.Check;
            if (check.Any(c => c.Kind != SocialFacts.Ok)) throw new SocialException($"Fix the check lines first: {string.Join(" ", check.Select(c => c.Text))}");

            var skipped = new List<string>();
            var wanted = post.Channels.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
            if (post.PhotoId is { } chosen && await db.SocialPhotos.Where(p => p.Id == chosen).Select(p => p.Consent).FirstOrDefaultAsync(ct) is null)
                throw new SocialException("Say what's in the photo first: \"Product only\" or \"Client - I have their OK\". Upload it again with one of them.");
            if (post.PhotoId is null)
            {
                foreach (var needsPhoto in SocialWriter.PhotoChannels.Where(wanted.Contains))
                {
                    wanted.Remove(needsPhoto);
                    skipped.Add($"{SocialWriter.Names(needsPhoto)} was skipped because it needs a photo.");
                }
            }
            if (wanted.Count == 0) throw new SocialException("Add a photo first. Instagram and TikTok need one.");

            var channels = await buffer.ChannelsAsync(ct);
            var targets = wanted.Select(service =>
            {
                var channel = channels.FirstOrDefault(c => c.Service == service && !c.Disconnected)
                    ?? throw new SocialException($"{SocialWriter.Names(service)} is not connected in Buffer. Connect it in Buffer first.");
                if (channel.Paused) throw new SocialException($"The {SocialWriter.Names(service)} queue is paused in Buffer. Unpause it first.");
                return channel;
            }).ToList();

            var version = post.Versions.MaxBy(v => v.Number)!;
            var photo = post.PhotoId is { } photoId ? buffer.PhotoUrl(photoId) : null;
            var created = new List<(string Service, string Id)>();
            foreach (var channel in targets)
            {
                try
                {
                    var text = version.Text;
                    created.Add((channel.Service, (await buffer.CreateAsync(channel, text, post.DueAt, photo, ct)).Id));
                }
                catch (BufferException ex)
                {
                    var left = await DeleteAllAsync(created, CancellationToken.None);
                    throw new SocialException($"{SocialWriter.Names(channel.Service)}: {ex.Message.TrimEnd('.')}. Nothing was scheduled."
                        + (left.Count == 0 ? "" : $" Delete the {string.Join(" and ", left.Select(l => SocialWriter.Names(l.Service)))} post in Buffer by hand."));
                }
            }

            post.BufferIds = Join(created);
            post.Status = SocialPostStatus.Scheduled;
            post.Error = null;
            post.UpdatedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(CancellationToken.None);
            return new(SocialWriter.Response(post), skipped);
        }
        finally
        {
            Gate.Release();
        }
    }

    public async Task<SocialPostResponse?> CancelAsync(Guid id, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var post = await db.SocialPosts.Include(p => p.Versions).FirstOrDefaultAsync(p => p.Id == id, ct);
            if (post is null) return null;
            if (post.Status != SocialPostStatus.Scheduled) throw new SocialException("Only a scheduled post can be cancelled.");
            var left = await DeleteAllAsync(Split(post.BufferIds), ct);
            post.BufferIds = left.Count == 0 ? null : Join(left);
            if (left.Count == 0) post.Status = SocialPostStatus.Draft;
            post.UpdatedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(CancellationToken.None);
            if (left.Count > 0) throw new SocialException($"Buffer would not cancel the {string.Join(" and ", left.Select(l => SocialWriter.Names(l.Service)))} post. It may already be posted.");
            return SocialWriter.Response(post);
        }
        finally
        {
            Gate.Release();
        }
    }

    public async Task<SocialPostResponse?> MoveAsync(Guid id, DateTimeOffset dueAt, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var post = await db.SocialPosts.Include(p => p.Versions).FirstOrDefaultAsync(p => p.Id == id, ct);
            if (post is null) return null;
            if (post.Status is not (SocialPostStatus.Draft or SocialPostStatus.Scheduled)) throw new SocialException("This post can't move.");
            var now = clock.GetUtcNow();
            if (dueAt < now + MinLead) throw new SocialException("Pick a time at least 10 minutes from now.");
            if (post.Status == SocialPostStatus.Scheduled)
            {
                if (post.DueAt < now + MinLead) throw new SocialException("It's about to post. Cancel it in Buffer if needed.");
                var moved = new List<(string Service, string Id)>();
                foreach (var item in Split(post.BufferIds))
                {
                    try
                    {
                        await buffer.MoveAsync(item.Id, dueAt, ct);
                        moved.Add(item);
                    }
                    catch (BufferException ex)
                    {
                        var stuck = new List<string>();
                        foreach (var back in moved)
                        {
                            try { await buffer.MoveAsync(back.Id, post.DueAt, CancellationToken.None); }
                            catch (BufferException) { stuck.Add(SocialWriter.Names(back.Service)); }
                        }
                        var old = TimeZoneInfo.ConvertTime(post.DueAt, StudioClock.Zone);
                        throw new SocialException($"{SocialWriter.Names(item.Service)}: {ex.Message.TrimEnd('.')}. Nothing was moved."
                            + (stuck.Count == 0 ? "" : $" In Buffer, move the {string.Join(" and ", stuck)} post back to {old:ddd MMM d h:mm tt} by hand."));
                    }
                }
            }
            post.DueAt = dueAt.ToUniversalTime();
            post.UpdatedAt = now;
            await db.SaveChangesAsync(CancellationToken.None);
            return SocialWriter.Response(post);
        }
        finally
        {
            Gate.Release();
        }
    }

    public async Task<SocialPostedResponse> PostedAsync(CancellationToken ct)
    {
        var posts = await db.SocialPosts.AsNoTracking().Include(p => p.Versions)
            .Where(p => p.Status == SocialPostStatus.Posted || p.Status == SocialPostStatus.Failed)
            .OrderByDescending(p => p.DueAt).Take(100).ToListAsync(ct);
        var since = clock.GetUtcNow() - StatsFor;
        var best = posts.Where(p => p.Status == SocialPostStatus.Posted && p.DueAt >= since && p.StatsAt is not null)
            .OrderByDescending(SocialWriter.Engagement).ThenByDescending(p => p.Impressions ?? 0).FirstOrDefault();
        return new([.. posts.Select(SocialWriter.Response)], best?.Id);
    }

    public async Task TickAsync(CancellationToken ct)
    {
        if (!Configured) return;
        var local = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), StudioClock.Zone);
        if (local.DayOfWeek == DayOfWeek.Friday && local.Hour >= 6 || local.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            try { await writer.PlanWeekAsync(SocialWriter.Monday(writer.Today).AddDays(7), TimerUser, ct); }
            catch (Exception ex) when (ex is SocialException or AssistantUnavailableException) { log.LogWarning("Sky could not plan next week's posts: {Reason}", ex.Message); }
        }
        await SyncAsync(ct);
    }

    public async Task SyncAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var due = await db.SocialPosts.Where(p => p.Status == SocialPostStatus.Scheduled && p.DueAt <= now).ToListAsync(ct);
        foreach (var post in due)
        {
            var links = new List<(string Service, string Id)>();
            var errors = new List<string>();
            foreach (var (service, bufferId) in Split(post.BufferIds))
            {
                try
                {
                    var status = await buffer.StatusAsync(bufferId, ct);
                    if (status.Error is not null || status.Status == "error") errors.Add($"{SocialWriter.Names(service)}: {status.Error ?? "Buffer could not post it."}");
                    else if (status.Status == "sent" || status.SentAt is not null) links.Add((service, status.Link ?? ""));
                }
                catch (BufferException ex)
                {
                    errors.Add($"{SocialWriter.Names(service)}: {ex.Message}");
                }
            }
            if (errors.Count > 0)
            {
                post.Status = SocialPostStatus.Failed;
                post.Error = SocialWriter.Cut(string.Join(" ", errors), 500);
            }
            else if (links.Count == Split(post.BufferIds).Count)
            {
                post.Status = SocialPostStatus.Posted;
                post.Links = SocialWriter.Cut(Join(links), 1000);
            }
            else continue;
            post.UpdatedAt = now;
        }
        await db.SaveChangesAsync(CancellationToken.None);
        await StatsAsync(now, ct);
    }

    private async Task StatsAsync(DateTimeOffset now, CancellationToken ct)
    {
        var since = now - StatsFor;
        var stale = now - StatsEvery;
        var posts = await db.SocialPosts.Where(p => p.Status == SocialPostStatus.Posted && p.DueAt >= since && (p.StatsAt == null || p.StatsAt <= stale)).ToListAsync(ct);
        if (posts.Count == 0) return;
        IReadOnlyList<BufferMetrics> metrics;
        try { metrics = await buffer.MetricsAsync(since, ct); }
        catch (BufferException ex)
        {
            log.LogWarning("Buffer would not send post numbers: {Reason}", ex.Message);
            return;
        }
        var byId = metrics.GroupBy(m => m.Id).ToDictionary(g => g.Key, g => g.First());
        foreach (var post in posts)
        {
            var found = Split(post.BufferIds).Select(i => byId.GetValueOrDefault(i.Id)).OfType<BufferMetrics>().ToList();
            int? Sum(string type) => found.Any(f => f.Values.ContainsKey(type)) ? (int)Math.Round(found.Sum(f => f.Values.GetValueOrDefault(type))) : null;
            post.Reactions = Sum("reactions");
            post.Comments = Sum("comments");
            post.Shares = Sum("shares");
            post.Impressions = Sum("impressions");
            post.Reach = Sum("reach");
            post.StatsAt = now;
        }
        await db.SaveChangesAsync(CancellationToken.None);
    }

    private async Task<List<(string Service, string Id)>> DeleteAllAsync(IEnumerable<(string Service, string Id)> ids, CancellationToken ct)
    {
        var left = new List<(string Service, string Id)>();
        foreach (var item in ids)
        {
            try { await buffer.DeleteAsync(item.Id, ct); }
            catch (BufferException ex)
            {
                log.LogWarning("Buffer would not delete {Service} post {Id}: {Reason}", item.Service, item.Id, ex.Message);
                left.Add(item);
            }
        }
        return left;
    }

    private static List<(string Service, string Id)> Split(string? ids) =>
        [.. (ids ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=', 2)).Where(p => p.Length == 2).Select(p => (p[0], p[1]))];

    private static string Join(IEnumerable<(string Service, string Id)> ids) => string.Join(';', ids.Select(i => $"{i.Service}={i.Id}"));
}
