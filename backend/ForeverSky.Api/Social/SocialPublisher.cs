using ForeverSky.Api.Assistant;
using ForeverSky.Data;
using ForeverSky.Domain.Social;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ForeverSky.Api.Social;

public record SocialApproveWeekResponse(int Approved, int Sent, IReadOnlyList<string> Problems);
public record SocialPostedResponse(IReadOnlyList<SocialPostResponse> Posts, Guid? BestId);

public class SocialPublisher(AppDbContext db, Buffer buffer, SocialWriter writer, IOptions<LlmOptions> llm, TimeProvider clock, ILogger<SocialPublisher> log)
{
    public const string TimerUser = "social-timer";
    public const int MaxWaiting = 9;
    public const string Missed = "It was not sent to Buffer in time. Pick a new time and approve it again.";
    public static readonly TimeSpan MinLead = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan StatsEvery = TimeSpan.FromHours(6);
    public static readonly TimeSpan StatsFor = TimeSpan.FromDays(30);
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public bool Configured => buffer.Configured && !string.IsNullOrWhiteSpace(llm.Value.ApiKey);

    public async Task<SocialPostResponse?> ApproveAsync(Guid id, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var post = await db.SocialPosts.Include(p => p.Versions).FirstOrDefaultAsync(p => p.Id == id, ct);
            if (post is null) return null;
            await ReadyAsync(post, ct);
            Hold(post);
            await db.SaveChangesAsync(CancellationToken.None);
            await FeedAsync(ct);
            return SocialWriter.Response(post);
        }
        finally
        {
            Gate.Release();
        }
    }

    public async Task<SocialApproveWeekResponse> ApproveWeekAsync(DateOnly week, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var (start, end) = (SocialWriter.Local(SocialWriter.Monday(week), 0), SocialWriter.Local(SocialWriter.Monday(week).AddDays(7), 0));
            var drafts = await db.SocialPosts.Include(p => p.Versions)
                .Where(p => p.Status == SocialPostStatus.Draft && p.DueAt >= start && p.DueAt < end).OrderBy(p => p.DueAt).ToListAsync(ct);
            var problems = new List<string>();
            var approved = new List<SocialPost>();
            foreach (var post in drafts)
            {
                try
                {
                    await ReadyAsync(post, ct);
                    Hold(post);
                    approved.Add(post);
                }
                catch (SocialException ex)
                {
                    problems.Add($"{TimeZoneInfo.ConvertTime(post.DueAt, StudioClock.Zone):ddd MMM d}: {ex.Message}");
                }
            }
            await db.SaveChangesAsync(CancellationToken.None);
            await FeedAsync(ct);
            return new(approved.Count, approved.Count(p => p.Status == SocialPostStatus.Scheduled), problems);
        }
        finally
        {
            Gate.Release();
        }
    }

    private async Task ReadyAsync(SocialPost post, CancellationToken ct)
    {
        if (post.Status != SocialPostStatus.Draft) throw new SocialException("Only a draft can be approved.");
        if (post.DueAt < clock.GetUtcNow() + MinLead) throw new SocialException("Pick a time at least 10 minutes from now.");
        var check = (await writer.DetailAsync(post.Id, ct))!.Check;
        if (check.Any(c => c.Kind != SocialFacts.Ok)) throw new SocialException($"Fix the check lines first: {string.Join(" ", check.Select(c => c.Text))}");
        if (post.PhotoId is not { } photoId) throw new SocialException("Add a photo first. Every post needs one.");
        if (await db.SocialPhotos.Where(p => p.Id == photoId).Select(p => p.Consent).FirstOrDefaultAsync(ct) is null)
            throw new SocialException("Say what's in the photo first: \"Product only\" or \"Client - I have their OK\". Upload it again with one of them.");
    }

    private void Hold(SocialPost post)
    {
        post.Status = SocialPostStatus.Approved;
        post.Error = null;
        post.UpdatedAt = clock.GetUtcNow();
    }

    private async Task FeedAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var waiting = await db.SocialPosts.Include(p => p.Versions).Where(p => p.Status == SocialPostStatus.Approved).OrderBy(p => p.DueAt).ToListAsync(ct);
        foreach (var late in waiting.Where(p => p.DueAt < now + MinLead))
        {
            late.Status = SocialPostStatus.Draft;
            late.Error = Missed;
            late.UpdatedAt = now;
        }
        var ready = waiting.Where(p => p.Status == SocialPostStatus.Approved).ToList();
        if (ready.Count > 0 && buffer.Configured) await SendAsync(ready, now, ct);
        await db.SaveChangesAsync(CancellationToken.None);
    }

    private async Task SendAsync(IReadOnlyList<SocialPost> ready, DateTimeOffset now, CancellationToken ct)
    {
        IReadOnlyList<BufferChannel> channels;
        Dictionary<string, int> queued;
        try
        {
            channels = await buffer.ChannelsAsync(ct);
            queued = new(await buffer.WaitingAsync(ct));
        }
        catch (BufferException ex)
        {
            log.LogWarning("Buffer would not say how many posts are waiting: {Reason}", ex.Message);
            return;
        }
        foreach (var post in ready)
        {
            var (targets, problem) = Targets(post, channels);
            if (problem is null && targets.Any(c => queued.GetValueOrDefault(c.Id) >= MaxWaiting)) problem = "";
            if (problem is null)
            {
                try { problem = await CreateAllAsync(post, targets, ct); }
                catch (BufferException ex) { problem = ex.Message; }
            }
            if (problem is null) foreach (var c in targets) queued[c.Id] = queued.GetValueOrDefault(c.Id) + 1;
            var error = string.IsNullOrEmpty(problem) ? null : SocialWriter.Cut(problem, 500);
            if (error != post.Error || problem is null) post.UpdatedAt = now;
            post.Error = error;
        }
    }

    private static (List<BufferChannel> Targets, string? Problem) Targets(SocialPost post, IReadOnlyList<BufferChannel> channels)
    {
        var targets = new List<BufferChannel>();
        foreach (var service in post.Channels.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var channel = channels.FirstOrDefault(c => c.Service == service && !c.Disconnected);
            if (channel is null) return (targets, $"{SocialWriter.Names(service)} is not connected in Buffer. Connect it in Buffer and the post goes out by itself.");
            if (channel.Paused) return (targets, $"The {SocialWriter.Names(service)} queue is paused in Buffer. Unpause it and the post goes out by itself.");
            targets.Add(channel);
        }
        return (targets, null);
    }

    private async Task<string?> CreateAllAsync(SocialPost post, IReadOnlyList<BufferChannel> targets, CancellationToken ct)
    {
        var text = post.Versions.MaxBy(v => v.Number)!.Text;
        var photo = buffer.PhotoUrl(post.PhotoId!.Value);
        var created = new List<(string Service, string Id)>();
        foreach (var channel in targets)
        {
            try
            {
                created.Add((channel.Service, (await buffer.CreateAsync(channel, text, post.DueAt, photo, ct)).Id));
            }
            catch (BufferException ex)
            {
                var left = await DeleteAllAsync(created, CancellationToken.None);
                return $"{SocialWriter.Names(channel.Service)}: {ex.Message.TrimEnd('.')}. It stays approved and tries again within the hour."
                    + (left.Count == 0 ? "" : $" Delete the {string.Join(" and ", left.Select(l => SocialWriter.Names(l.Service)))} post in Buffer by hand.");
            }
        }
        post.BufferIds = Join(created);
        post.Status = SocialPostStatus.Scheduled;
        return null;
    }

    public async Task<SocialPostResponse?> CancelAsync(Guid id, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var post = await db.SocialPosts.Include(p => p.Versions).FirstOrDefaultAsync(p => p.Id == id, ct);
            if (post is null) return null;
            if (post.Status == SocialPostStatus.Approved)
            {
                post.Status = SocialPostStatus.Draft;
                post.Error = null;
                post.UpdatedAt = clock.GetUtcNow();
                await db.SaveChangesAsync(CancellationToken.None);
                return SocialWriter.Response(post);
            }
            if (post.Status != SocialPostStatus.Scheduled) throw new SocialException("Only an approved post can be cancelled.");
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
            if (post.Status is not (SocialPostStatus.Draft or SocialPostStatus.Approved or SocialPostStatus.Scheduled)) throw new SocialException("This post can't move.");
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
        if (!buffer.Configured) return;
        var local = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), StudioClock.Zone);
        if (Configured && (local.DayOfWeek == DayOfWeek.Friday && local.Hour >= 6 || local.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday))
        {
            try { await writer.PlanWeekAsync(SocialWriter.Monday(writer.Today).AddDays(7), TimerUser, ct); }
            catch (Exception ex) when (ex is SocialException or AssistantUnavailableException) { log.LogWarning("Sky could not plan next week's posts: {Reason}", ex.Message); }
        }
        await SyncAsync(ct);
        await Gate.WaitAsync(ct);
        try { await FeedAsync(ct); }
        finally { Gate.Release(); }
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
            catch (BufferException ex) when (Buffer.Gone(ex))
            {
                log.LogInformation("Buffer no longer has {Service} post {Id}", item.Service, item.Id);
            }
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
