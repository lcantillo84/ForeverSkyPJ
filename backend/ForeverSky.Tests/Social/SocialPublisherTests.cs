using System.Net;
using System.Text;
using System.Text.Json;
using ForeverSky.Api.Assistant;
using ForeverSky.Api.Social;
using ForeverSky.Data;
using ForeverSky.Domain.Social;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Buffer = ForeverSky.Api.Social.Buffer;

namespace ForeverSky.Tests.Social;

public class SocialPublisherTests
{
    private const string Clean = "Silver bracelets are $75 at Forever Sky. #permanentjewelry";
    private static readonly DateTimeOffset Thursday = new(2026, 12, 3, 15, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Friday = new(2026, 12, 4, 15, 0, 0, TimeSpan.Zero);
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly FakeBuffer _api = new();
    private readonly FakeModel _model = new();
    private DateTimeOffset _now = Thursday;

    public SocialPublisherTests() => Buffer.RetryDelays = [TimeSpan.Zero];

    private class Clock(Func<DateTimeOffset> now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now();
    }

    private class FakeModel : IChatModel
    {
        public List<ChatRequest> Requests { get; } = [];

        public Task<ChatReply> SendAsync(ChatRequest request, CancellationToken ct)
        {
            Requests.Add(request);
            var count = request.Schema is null ? 0 : ((UserTurn)request.Turns[0]).Text.Split('\n').Count(l => l.Length > 2 && char.IsDigit(l[0]) && l[1] == '.' && l.Contains(", "));
            var text = request.Schema is null ? Clean : JsonSerializer.Serialize(new { posts = Enumerable.Range(0, count).Select(_ => new { text = Clean, photoIdea = "A coated wall.", idea = 0 }) });
            return Task.FromResult(new ChatReply(text, [], 1000, 300, false, null, 0, 0, "end_turn"));
        }
    }

    private class FakeLibrary(AppDbContext db) : StudioFacts(db, TimeProvider.System)
    {
        public override Task<IReadOnlyList<StudioFactHit>> SearchAsync(string question, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<StudioFactHit>>([new("Prices · Silver tier prices", "Silver: Bracelet $75, Anklet $95, Ring $50, Necklace $130, Hand chain $140.")]);
    }

    private (SocialPublisher Publisher, SocialWriter Writer) Make(bool bufferKey = true, string site = "https://foreversky.test")
    {
        var clock = new Clock(() => _now);
        var llm = Options.Create(new LlmOptions { ApiKey = "test-key" });
        var ai = new AssistantService(_model, llm, _db, new ServiceCollection().BuildServiceProvider(), clock);
        var writer = new SocialWriter(_db, _model, ai, new FakeLibrary(_db), llm, clock, NullLogger<SocialWriter>.Instance);
        var buffer = new Buffer(new HttpClient(_api), Options.Create(new BufferOptions { ApiKey = bufferKey ? $"key-{Guid.NewGuid()}" : "", PublicBaseUrl = site }));
        return (new SocialPublisher(_db, buffer, writer, llm, clock, NullLogger<SocialPublisher>.Instance), writer);
    }

    private async Task<SocialPost> AddPost(string channels = "tiktok,facebook", SocialPostStatus status = SocialPostStatus.Draft, string text = Clean, DateTimeOffset? due = null, string? bufferIds = null, Guid? photo = null)
    {
        var post = new SocialPost
        {
            Id = Guid.NewGuid(), DueAt = due ?? _now.AddDays(1), Channels = channels, Status = status, BufferIds = bufferIds, PhotoId = photo,
            Versions = [new SocialPostVersion { Number = 1, Text = text, CreatedAt = _now }],
        };
        if (photo is { } photoId) _db.SocialPhotos.Add(new SocialPhoto { Id = photoId, ContentType = "image/jpeg", Consent = PhotoConsent.Product, Bytes = [1] });
        _db.SocialPosts.Add(post);
        await _db.SaveChangesAsync();
        return post;
    }

    [Fact]
    public async Task Approve_creates_one_buffer_post_per_channel_and_schedules()
    {
        var photo = Guid.NewGuid();
        var post = await AddPost(photo: photo);
        await _db.SaveChangesAsync();

        var result = await Make().Publisher.ApproveAsync(post.Id, default);

        Assert.Equal("Scheduled", result!.Status);
        var creates = _api.Queries.Where(q => q.Contains("createPost")).ToList();
        Assert.Equal(2, creates.Count);
        Assert.All(creates, q => Assert.Contains($"/api/social/photos/{photo}", q));
        Assert.Equal("tiktok=b-ch-tt;facebook=b-ch-fb", (await _db.SocialPosts.SingleAsync()).BufferIds);
    }

    [Theory]
    [InlineData("instagram,facebook")]
    [InlineData("tiktok,facebook")]
    [InlineData("facebook")]
    public async Task A_post_without_a_photo_is_never_approved_not_even_as_text_only_facebook(string channels)
    {
        var post = await AddPost(channels);

        var ex = await Assert.ThrowsAsync<SocialException>(() => Make().Publisher.ApproveAsync(post.Id, default));

        Assert.Equal("Add a photo first. Every post needs one.", ex.Message);
        Assert.Empty(_api.Queries);
        Assert.Equal(SocialPostStatus.Draft, (await _db.SocialPosts.SingleAsync()).Status);
    }

    [Fact]
    public async Task Approve_is_blocked_by_a_fix_line()
    {
        var post = await AddPost(text: "Silver bracelets are $70 and never tarnish.");

        var ex = await Assert.ThrowsAsync<SocialException>(() => Make().Publisher.ApproveAsync(post.Id, default));

        Assert.Contains("\"$70\" is not in Studio Facts.", ex.Message);
        Assert.Contains("\"never tarnish\"", ex.Message);
        Assert.Empty(_api.Queries);
        Assert.Equal(SocialPostStatus.Draft, (await _db.SocialPosts.SingleAsync()).Status);
    }

    [Fact]
    public async Task A_photo_without_a_consent_choice_can_never_be_scheduled()
    {
        var photo = Guid.NewGuid();
        var post = await AddPost("instagram,facebook");
        _db.SocialPhotos.Add(new SocialPhoto { Id = photo, ContentType = "image/jpeg", Bytes = [1] });
        post.PhotoId = photo;
        await _db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<SocialException>(() => Make().Publisher.ApproveAsync(post.Id, default));

        Assert.StartsWith("Say what's in the photo first", ex.Message);
        Assert.Empty(_api.Queries);
        Assert.Equal(SocialPostStatus.Draft, (await _db.SocialPosts.SingleAsync()).Status);
    }

    [Fact]
    public async Task A_client_photo_with_their_ok_is_scheduled()
    {
        var photo = Guid.NewGuid();
        var post = await AddPost("instagram", photo: photo);
        (await _db.SocialPhotos.SingleAsync()).Consent = PhotoConsent.ClientOk;
        await _db.SaveChangesAsync();

        var result = await Make().Publisher.ApproveAsync(post.Id, default);

        Assert.Equal("Scheduled", result!.Status);
    }

    [Fact]
    public async Task Approve_is_blocked_by_a_near_copy_of_a_posted_post()
    {
        await AddPost(status: SocialPostStatus.Posted, due: _now.AddDays(-7), text: "Silver bracelets are $75 at Forever Sky. Book now. #permanentjewelry");
        var post = await AddPost();

        var ex = await Assert.ThrowsAsync<SocialException>(() => Make().Publisher.ApproveAsync(post.Id, default));

        Assert.Contains("Very similar to the post on Nov 26.", ex.Message);
        Assert.Empty(_api.Queries);
    }

    [Fact]
    public async Task Approve_is_blocked_by_a_fill_line()
    {
        var post = await AddPost(text: "Join us at [check: event place] this Saturday. #permanentjewelry");

        await Assert.ThrowsAsync<SocialException>(() => Make().Publisher.ApproveAsync(post.Id, default));

        Assert.Empty(_api.Queries);
    }

    [Fact]
    public async Task Approve_needs_ten_minutes_of_lead_time()
    {
        var post = await AddPost(due: _now.AddMinutes(9));

        await Assert.ThrowsAsync<SocialException>(() => Make().Publisher.ApproveAsync(post.Id, default));

        Assert.Empty(_api.Queries);
    }

    [Theory]
    [InlineData(SocialPostStatus.Rejected)]
    [InlineData(SocialPostStatus.Scheduled)]
    [InlineData(SocialPostStatus.Posted)]
    public async Task Only_a_draft_can_be_approved(SocialPostStatus status)
    {
        var post = await AddPost(status: status);

        await Assert.ThrowsAsync<SocialException>(() => Make().Publisher.ApproveAsync(post.Id, default));

        Assert.Empty(_api.Queries);
    }

    [Fact]
    public async Task Sync_never_calls_buffer_for_drafts_or_rejected_posts()
    {
        await AddPost(due: _now.AddHours(-2));
        await AddPost(status: SocialPostStatus.Rejected, due: _now.AddHours(-2));
        await AddPost(status: SocialPostStatus.Scheduled, due: _now.AddHours(2), bufferIds: "tiktok=b1");

        await Make().Publisher.SyncAsync(default);

        Assert.Empty(_api.Queries);
    }

    [Fact]
    public async Task A_partial_failure_deletes_what_was_created_and_keeps_the_post_approved_to_try_again()
    {
        var post = await AddPost(photo: Guid.NewGuid());
        _api.FailChannel = "ch-fb";

        var result = await Make().Publisher.ApproveAsync(post.Id, default);

        Assert.Equal("Facebook: Channel is disconnected. It stays approved and tries again within the hour.", result!.Error);
        Assert.Contains("deletePost(input: { id: \"b-ch-tt\" })", Assert.Single(_api.Queries, q => q.Contains("deletePost")));
        var saved = await _db.SocialPosts.SingleAsync();
        Assert.Equal(SocialPostStatus.Approved, saved.Status);
        Assert.Null(saved.BufferIds);
    }

    [Fact]
    public async Task A_disconnected_channel_holds_the_post_before_anything_is_created()
    {
        var post = await AddPost("tiktok,facebook", photo: Guid.NewGuid());
        _api.DisconnectedFacebook = true;

        var result = await Make().Publisher.ApproveAsync(post.Id, default);

        Assert.Equal("Approved", result!.Status);
        Assert.StartsWith("Facebook is not connected in Buffer.", result.Error);
        Assert.DoesNotContain(_api.Queries, q => q.Contains("createPost"));
    }

    [Fact]
    public async Task Approve_holds_the_post_in_the_app_while_buffer_has_no_free_spot()
    {
        var post = await AddPost("tiktok,facebook", photo: Guid.NewGuid());
        _api.Waiting = Waiting(("ch-fb", SocialPublisher.MaxWaiting));

        var result = await Make().Publisher.ApproveAsync(post.Id, default);

        Assert.Equal(("Approved", null), (result!.Status, result.Error));
        Assert.DoesNotContain(_api.Queries, q => q.Contains("createPost"));
    }

    [Fact]
    public async Task Approve_week_sends_what_fits_holds_the_rest_and_lists_what_needs_fixing()
    {
        _api.Waiting = Waiting(("ch-fb", SocialPublisher.MaxWaiting - 1));
        var first = await AddPost("facebook", text: "Practice welds all afternoon while the babies napped. #permanentjewelry", due: _now.AddDays(1), photo: Guid.NewGuid());
        var second = await AddPost("facebook", text: "Meet my welder: a tiny spark and no clasp. #permanentjewelry #bocaraton", due: _now.AddDays(2), photo: Guid.NewGuid());
        await AddPost("instagram,facebook", text: "The first two of many anklets. #permanentjewelry", due: _now.AddDays(1).AddHours(2));
        await AddPost("facebook", text: "Gold or silver for my first chain? #permanentjewelry", due: _now.AddDays(8), photo: Guid.NewGuid());

        var result = await Make().Publisher.ApproveWeekAsync(DateOnly.FromDateTime(_now.Date), default);

        Assert.Equal((2, 1), (result.Approved, result.Sent));
        Assert.Equal("Fri Dec 4: Add a photo first. Every post needs one.", Assert.Single(result.Problems));
        Assert.Equal(SocialPostStatus.Scheduled, (await _db.SocialPosts.SingleAsync(p => p.Id == first.Id)).Status);
        Assert.Equal(SocialPostStatus.Approved, (await _db.SocialPosts.SingleAsync(p => p.Id == second.Id)).Status);
        Assert.Single(_api.Queries, q => q.Contains("createPost"));
    }

    [Fact]
    public async Task The_timer_sends_held_posts_in_time_order_once_spots_open()
    {
        var later = await AddPost("facebook", SocialPostStatus.Approved, due: _now.AddDays(3), photo: Guid.NewGuid());
        var sooner = await AddPost("facebook", SocialPostStatus.Approved, due: _now.AddDays(2), photo: Guid.NewGuid());
        _api.Waiting = Waiting(("ch-fb", SocialPublisher.MaxWaiting - 1));

        await Make().Publisher.TickAsync(default);

        Assert.Equal(SocialPostStatus.Scheduled, (await _db.SocialPosts.SingleAsync(p => p.Id == sooner.Id)).Status);
        Assert.Equal(SocialPostStatus.Approved, (await _db.SocialPosts.SingleAsync(p => p.Id == later.Id)).Status);

        _api.Waiting = Waiting(("ch-fb", 3));
        await Make().Publisher.TickAsync(default);

        Assert.Equal(SocialPostStatus.Scheduled, (await _db.SocialPosts.SingleAsync(p => p.Id == later.Id)).Status);
        Assert.Equal(2, _api.Queries.Count(q => q.Contains("createPost")));
    }

    [Fact]
    public async Task A_held_post_that_misses_its_time_goes_back_to_draft_with_the_reason()
    {
        var post = await AddPost("facebook", SocialPostStatus.Approved, due: _now.AddMinutes(5), photo: Guid.NewGuid());

        await Make().Publisher.TickAsync(default);

        var saved = await _db.SocialPosts.SingleAsync();
        Assert.Equal((SocialPostStatus.Draft, SocialPublisher.Missed), (saved.Status, saved.Error));
        Assert.DoesNotContain(_api.Queries, q => q.Contains("createPost"));
    }

    [Fact]
    public async Task Before_the_site_is_live_an_approved_post_waits_with_the_reason()
    {
        var post = await AddPost("instagram,facebook", photo: Guid.NewGuid());

        var result = await Make(site: "").Publisher.ApproveAsync(post.Id, default);

        Assert.Equal("Approved", result!.Status);
        Assert.StartsWith("Photo posts work once the site is live", result.Error);
        Assert.DoesNotContain(_api.Queries, q => q.Contains("createPost"));
    }

    [Fact]
    public async Task Cancel_an_approved_post_that_is_still_in_the_app_never_calls_buffer()
    {
        var post = await AddPost(status: SocialPostStatus.Approved, photo: Guid.NewGuid());

        var result = await Make().Publisher.CancelAsync(post.Id, default);

        Assert.Equal("Draft", result!.Status);
        Assert.Empty(_api.Queries);
    }

    [Fact]
    public async Task Move_an_approved_post_that_is_still_in_the_app_changes_only_its_time()
    {
        var post = await AddPost(status: SocialPostStatus.Approved, photo: Guid.NewGuid());

        var moved = await Make().Publisher.MoveAsync(post.Id, _now.AddDays(2), default);

        Assert.Equal((_now.AddDays(2), "Approved"), (moved!.DueAt, moved.Status));
        Assert.Empty(_api.Queries);
    }

    private static string Waiting(params (string Channel, int Count)[] counts) =>
        "{\"data\":{\"posts\":{\"edges\":[" + string.Join(",", counts.SelectMany(c => Enumerable.Range(0, c.Count).Select(i => $"{{\"node\":{{\"id\":\"{c.Channel}-{i}\",\"channelId\":\"{c.Channel}\"}}}}"))) + "]}}}";

    [Fact]
    public async Task Cancel_deletes_every_buffer_post_and_returns_to_draft()
    {
        var post = await AddPost(status: SocialPostStatus.Scheduled, bufferIds: "tiktok=b1;facebook=b2");

        var result = await Make().Publisher.CancelAsync(post.Id, default);

        Assert.Equal("Draft", result!.Status);
        var deletes = _api.Queries.Where(q => q.Contains("deletePost")).ToList();
        Assert.Contains(deletes, q => q.Contains("\"b1\""));
        Assert.Contains(deletes, q => q.Contains("\"b2\""));
        Assert.Null((await _db.SocialPosts.SingleAsync()).BufferIds);
    }

    [Fact]
    public async Task Cancel_keeps_the_post_scheduled_when_buffer_refuses()
    {
        var post = await AddPost(status: SocialPostStatus.Scheduled, bufferIds: "tiktok=b1;facebook=b2");
        _api.FailDelete = "b2";

        await Assert.ThrowsAsync<SocialException>(() => Make().Publisher.CancelAsync(post.Id, default));

        var saved = await _db.SocialPosts.SingleAsync();
        Assert.Equal(SocialPostStatus.Scheduled, saved.Status);
        Assert.Equal("facebook=b2", saved.BufferIds);
    }

    [Fact]
    public async Task Cancel_moves_a_post_back_to_draft_when_it_was_already_deleted_in_buffer()
    {
        var post = await AddPost(status: SocialPostStatus.Scheduled, bufferIds: "instagram=b1;facebook=b2");
        _api.GoneDelete.Add("b1");
        _api.GoneDelete.Add("b2");

        var result = await Make().Publisher.CancelAsync(post.Id, default);

        Assert.Equal("Draft", result!.Status);
        Assert.Null((await _db.SocialPosts.SingleAsync()).BufferIds);
    }

    [Fact]
    public async Task Cancel_needs_a_scheduled_post()
    {
        var post = await AddPost();

        await Assert.ThrowsAsync<SocialException>(() => Make().Publisher.CancelAsync(post.Id, default));

        Assert.Empty(_api.Queries);
    }

    [Fact]
    public async Task Move_a_draft_changes_only_its_time()
    {
        var post = await AddPost();

        var moved = await Make().Publisher.MoveAsync(post.Id, _now.AddDays(2), default);

        Assert.Equal((_now.AddDays(2), "Draft"), (moved!.DueAt, moved.Status));
        Assert.Equal("tiktok,facebook", (await _db.SocialPosts.SingleAsync()).Channels);
        Assert.Empty(_api.Queries);
    }

    [Fact]
    public async Task Move_a_scheduled_post_edits_each_buffer_post_and_keeps_the_ids()
    {
        var post = await AddPost(status: SocialPostStatus.Scheduled, bufferIds: "tiktok=b1;facebook=b2");

        var moved = await Make().Publisher.MoveAsync(post.Id, _now.AddDays(2), default);

        var edits = _api.Queries.Where(q => q.Contains("editPost")).ToList();
        Assert.Equal(2, edits.Count);
        Assert.Contains("id: \"b1\" mode: customScheduled dueAt: \"2026-12-05T15:00:00Z\"", edits[0]);
        Assert.Contains("id: \"b2\" mode: customScheduled dueAt: \"2026-12-05T15:00:00Z\"", edits[1]);
        Assert.DoesNotContain(_api.Queries, q => q.Contains("createPost") || q.Contains("deletePost"));
        var saved = await _db.SocialPosts.SingleAsync();
        Assert.Equal((SocialPostStatus.Scheduled, "tiktok=b1;facebook=b2", _now.AddDays(2)), (saved.Status, saved.BufferIds, saved.DueAt));
        Assert.Equal("Scheduled", moved!.Status);
    }

    [Fact]
    public async Task A_failed_move_puts_the_others_back_and_changes_nothing()
    {
        var post = await AddPost(status: SocialPostStatus.Scheduled, bufferIds: "tiktok=b1;facebook=b2");
        _api.EditsAllowed["b2"] = 0;

        var ex = await Assert.ThrowsAsync<SocialException>(() => Make().Publisher.MoveAsync(post.Id, _now.AddDays(2), default));

        Assert.Equal("Facebook: Post not found. Nothing was moved.", ex.Message);
        var b1 = _api.Queries.Where(q => q.Contains("editPost") && q.Contains("\"b1\"")).ToList();
        Assert.Equal(2, b1.Count);
        Assert.Contains("2026-12-04T15:00:00Z", b1[1]);
        Assert.Equal(post.DueAt, (await _db.SocialPosts.SingleAsync()).DueAt);
    }

    [Fact]
    public async Task A_post_buffer_wont_put_back_is_named_for_a_fix_by_hand()
    {
        var post = await AddPost(status: SocialPostStatus.Scheduled, bufferIds: "tiktok=b1;facebook=b2");
        _api.EditsAllowed["b1"] = 1;
        _api.EditsAllowed["b2"] = 0;

        var ex = await Assert.ThrowsAsync<SocialException>(() => Make().Publisher.MoveAsync(post.Id, _now.AddDays(2), default));

        Assert.EndsWith("In Buffer, move the TikTok post back to Fri Dec 4 10:00 AM by hand.", ex.Message);
        Assert.Equal(post.DueAt, (await _db.SocialPosts.SingleAsync()).DueAt);
    }

    [Theory]
    [InlineData(SocialPostStatus.Draft, 60 * 24, -60, "Pick a time at least 10 minutes from now.")]
    [InlineData(SocialPostStatus.Draft, 60 * 24, 9, "Pick a time at least 10 minutes from now.")]
    [InlineData(SocialPostStatus.Posted, 60 * 24, 60 * 48, "This post can't move.")]
    [InlineData(SocialPostStatus.Failed, 60 * 24, 60 * 48, "This post can't move.")]
    [InlineData(SocialPostStatus.Rejected, 60 * 24, 60 * 48, "This post can't move.")]
    [InlineData(SocialPostStatus.Scheduled, 5, 60 * 48, "It's about to post. Cancel it in Buffer if needed.")]
    public async Task Move_refuses(SocialPostStatus status, int dueInMinutes, int moveToMinutes, string message)
    {
        var post = await AddPost(status: status, due: _now.AddMinutes(dueInMinutes), bufferIds: "tiktok=b1");

        var ex = await Assert.ThrowsAsync<SocialException>(() => Make().Publisher.MoveAsync(post.Id, _now.AddMinutes(moveToMinutes), default));

        Assert.Equal(message, ex.Message);
        Assert.Empty(_api.Queries);
        Assert.Equal(_now.AddMinutes(dueInMinutes), (await _db.SocialPosts.SingleAsync()).DueAt);
    }

    [Fact]
    public async Task The_timer_plans_next_week_once_on_friday()
    {
        _now = Friday;
        var (publisher, _) = Make();

        await publisher.TickAsync(default);
        await publisher.TickAsync(default);

        Assert.Single(_model.Requests);
        var posts = await _db.SocialPosts.OrderBy(p => p.DueAt).ToListAsync();
        Assert.Equal(7, posts.Count);
        Assert.Equal(new DateTimeOffset(2026, 12, 8, 0, 0, 0, TimeSpan.Zero), posts[0].DueAt);
        Assert.Equal(SocialPublisher.TimerUser, (await _db.AiUsage.SingleAsync()).UserId);
    }

    [Fact]
    public async Task The_timer_does_not_plan_before_friday_morning()
    {
        _now = new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

        await Make().Publisher.TickAsync(default);

        Assert.Empty(_model.Requests);
    }

    [Fact]
    public async Task The_timer_moves_sent_posts_to_posted_with_their_links()
    {
        await AddPost(status: SocialPostStatus.Scheduled, due: _now.AddHours(-1), bufferIds: "tiktok=b1;facebook=b2");
        _api.Statuses["b1"] = """{"id":"b1","status":"sent","sentAt":"2026-12-03T14:00:00Z","externalLink":"https://tiktok.com/p/1","error":null}""";
        _api.Statuses["b2"] = """{"id":"b2","status":"sent","sentAt":"2026-12-03T14:00:00Z","externalLink":"https://facebook.com/p/2","error":null}""";

        await Make().Publisher.TickAsync(default);

        var saved = await _db.SocialPosts.SingleAsync();
        Assert.Equal(SocialPostStatus.Posted, saved.Status);
        Assert.Equal("tiktok=https://tiktok.com/p/1;facebook=https://facebook.com/p/2", saved.Links);
        Assert.Empty(_model.Requests);
    }

    [Fact]
    public async Task The_timer_marks_a_buffer_error_as_failed_and_waits_on_pending_posts()
    {
        var failed = await AddPost(status: SocialPostStatus.Scheduled, due: _now.AddHours(-1), bufferIds: "facebook=b2");
        var pending = await AddPost(status: SocialPostStatus.Scheduled, due: _now.AddMinutes(-5), bufferIds: "tiktok=b3");
        _api.Statuses["b2"] = """{"id":"b2","status":"error","sentAt":null,"externalLink":null,"error":{"message":"Image too small"}}""";
        _api.Statuses["b3"] = """{"id":"b3","status":"sending","sentAt":null,"externalLink":null,"error":null}""";

        await Make().Publisher.SyncAsync(default);

        var f = await _db.SocialPosts.SingleAsync(p => p.Id == failed.Id);
        Assert.Equal((SocialPostStatus.Failed, "Facebook: Image too small"), (f.Status, f.Error));
        Assert.Equal(SocialPostStatus.Scheduled, (await _db.SocialPosts.SingleAsync(p => p.Id == pending.Id)).Status);
    }

    [Fact]
    public async Task The_timer_does_nothing_without_a_buffer_key()
    {
        _now = Friday;
        await AddPost(status: SocialPostStatus.Scheduled, due: _now.AddHours(-1), bufferIds: "tiktok=b1");

        await Make(bufferKey: false).Publisher.TickAsync(default);

        Assert.Empty(_api.Queries);
        Assert.Empty(_model.Requests);
    }

    [Fact]
    public async Task Reject_saves_the_reason_and_writes_a_replacement_in_the_same_slot()
    {
        var post = await AddPost("instagram,facebook");
        var (_, writer) = Make();

        var replacement = await writer.RejectAsync(post.Id, "Too salesy", "u1", default);

        var rejected = await _db.SocialPosts.SingleAsync(p => p.Id == post.Id);
        Assert.Equal((SocialPostStatus.Rejected, "Too salesy"), (rejected.Status, rejected.RejectReason));
        Assert.Equal((post.DueAt, "Draft"), (replacement!.DueAt, replacement.Status));
        Assert.Equal(["instagram", "facebook"], replacement.Channels);
        Assert.Contains("Too salesy", ((UserTurn)_model.Requests.Single().Turns[0]).Text);
        Assert.Empty(_api.Queries);
    }

    [Fact]
    public async Task Reject_needs_a_draft()
    {
        var post = await AddPost(status: SocialPostStatus.Scheduled);

        await Assert.ThrowsAsync<SocialException>(() => Make().Writer.RejectAsync(post.Id, "No", "u1", default));

        Assert.Empty(_model.Requests);
    }

    [Fact]
    public async Task Posted_lists_posted_and_failed_newest_first()
    {
        var older = await AddPost(status: SocialPostStatus.Posted, due: _now.AddDays(-7));
        var newer = await AddPost(status: SocialPostStatus.Failed, due: _now.AddDays(-1));
        await AddPost();

        var posted = await Make().Publisher.PostedAsync(default);

        Assert.Equal([newer.Id, older.Id], posted.Posts.Select(p => p.Id));
        Assert.Null(posted.BestId);
    }

    private const string LiveTikTok = """{"id":"6b0c2f7429c771e720a924b2","metrics":[{"type":"reactions","value":0},{"type":"comments","value":0},{"type":"engagementRate","value":0},{"type":"impressions","value":45},{"type":"reach","value":31}]}""";

    private static string Metrics(params string[] nodes) => "{\"data\":{\"posts\":{\"edges\":[" + string.Join(",", nodes.Select(n => "{\"node\":" + n + "}")) + "]}}}";

    [Fact]
    public async Task Sync_saves_the_real_tiktok_numbers_and_leaves_missing_ones_empty()
    {
        var post = await AddPost("tiktok", SocialPostStatus.Posted, due: _now.AddDays(-4), bufferIds: "tiktok=6b0c2f7429c771e720a924b2");
        _api.Metrics = Metrics(LiveTikTok);

        await Make().Publisher.SyncAsync(default);

        var query = Assert.Single(_api.Queries, q => q.Contains("posts("));
        Assert.Contains("filter: { status: [sent] dueAt: { start: \"2026-11-03T15:00:00Z\" } }", query);
        var saved = await _db.SocialPosts.SingleAsync(p => p.Id == post.Id);
        Assert.Equal((0, 0, (int?)null, 45, 31, _now), (saved.Reactions, saved.Comments, saved.Shares, saved.Impressions, saved.Reach, saved.StatsAt));
        var stats = SocialWriter.Response(saved).Stats!;
        Assert.Null(stats.Shares);
    }

    [Fact]
    public async Task Sync_adds_up_the_channels_of_one_post()
    {
        var post = await AddPost("tiktok,facebook", SocialPostStatus.Posted, due: _now.AddDays(-1), bufferIds: "tiktok=6b0c2f7429c771e720a924b2;facebook=fb1");
        _api.Metrics = Metrics(LiveTikTok, """{"id":"fb1","metrics":[{"type":"reactions","value":3},{"type":"likes","value":2},{"type":"comments","value":1},{"type":"shares","value":2},{"type":"impressions","value":10.4}]}""");

        await Make().Publisher.SyncAsync(default);

        var saved = await _db.SocialPosts.SingleAsync(p => p.Id == post.Id);
        Assert.Equal((3, 1, (int?)2, 55, 31), (saved.Reactions, saved.Comments, saved.Shares, saved.Impressions, saved.Reach));
    }

    [Fact]
    public async Task Sync_asks_buffer_for_numbers_once_for_all_posts_and_not_again_for_6_hours()
    {
        await AddPost("tiktok", SocialPostStatus.Posted, due: _now.AddDays(-2), bufferIds: "tiktok=a1");
        await AddPost("tiktok", SocialPostStatus.Posted, due: _now.AddDays(-9), bufferIds: "tiktok=a2");
        await AddPost("tiktok", SocialPostStatus.Posted, due: _now.AddDays(-31), bufferIds: "tiktok=a3");
        var start = _now;

        await Make().Publisher.SyncAsync(default);
        _now = start.AddHours(5).AddMinutes(59);
        await Make().Publisher.SyncAsync(default);
        Assert.Single(_api.Queries, q => q.Contains("posts("));

        _now = start.AddHours(6);
        await Make().Publisher.SyncAsync(default);
        Assert.Equal(2, _api.Queries.Count(q => q.Contains("posts(")));
        Assert.Null((await _db.SocialPosts.SingleAsync(p => p.BufferIds == "tiktok=a3")).StatsAt);
    }

    [Fact]
    public async Task A_buffer_error_on_numbers_keeps_the_old_numbers_and_tries_again_next_hour()
    {
        var post = await AddPost("tiktok", SocialPostStatus.Posted, due: _now.AddDays(-1), bufferIds: "tiktok=a1");
        _api.Metrics = """{"errors":[{"message":"Too many requests","extensions":{"code":"RATE_LIMIT_EXCEEDED"}}]}""";

        await Make().Publisher.SyncAsync(default);

        Assert.Null((await _db.SocialPosts.SingleAsync(p => p.Id == post.Id)).StatsAt);
    }

    [Fact]
    public async Task Posted_marks_the_best_post_of_the_last_30_days()
    {
        async Task<SocialPost> Add(int days, int reactions, int comments, int impressions)
        {
            var p = await AddPost("tiktok", SocialPostStatus.Posted, due: _now.AddDays(-days));
            (p.Reactions, p.Comments, p.Impressions, p.StatsAt) = (reactions, comments, impressions, _now);
            await _db.SaveChangesAsync();
            return p;
        }
        await Add(40, 50, 9, 900);
        await Add(3, 2, 1, 40);
        var best = await Add(10, 3, 0, 60);
        await Add(5, 3, 0, 45);

        Assert.Equal(best.Id, (await Make().Publisher.PostedAsync(default)).BestId);
    }

    private sealed class FakeBuffer : HttpMessageHandler
    {
        public List<string> Queries { get; } = [];
        public Dictionary<string, string> Statuses { get; } = [];
        public string? FailChannel { get; set; }
        public string? FailDelete { get; set; }
        public HashSet<string> GoneDelete { get; } = [];
        public bool DisconnectedFacebook { get; set; }
        public Dictionary<string, int> EditsAllowed { get; } = [];
        public string Metrics { get; set; } = """{"data":{"posts":{"edges":[]}}}""";
        public string Waiting { get; set; } = """{"data":{"posts":{"edges":[]}}}""";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var q = body.RootElement.GetProperty("query").GetString()!;
            Queries.Add(q);
            var json = q switch
            {
                _ when q.Contains("organizations") => """{"data":{"account":{"organizations":[{"id":"org-1","name":"Forever Sky"}]}}}""",
                _ when q.Contains("channels(") => $$$"""{"data":{"channels":[{{{Channel("ch-tt", "tiktok", false)}}},{{{Channel("ch-ig", "instagram", false)}}},{{{Channel("ch-fb", "facebook", DisconnectedFacebook)}}}]}}""",
                _ when q.Contains("createPost") => FailChannel is { } fail && q.Contains($"\"{fail}\"")
                    ? """{"data":{"createPost":{"message":"Channel is disconnected"}}}"""
                    : JsonSerializer.Serialize(new { data = new { createPost = new { post = new { id = $"b-{Between(q, "channelId: \"")}", status = "scheduled" } } } }),
                _ when q.Contains("editPost") => Edit(Between(q, "id: \"")),
                _ when q.Contains("deletePost") && GoneDelete.Contains(Between(q, "id: \"")) => """{"data":{"deletePost":{"message":"Document not found"}}}""",
                _ when q.Contains("deletePost") => FailDelete is { } id && q.Contains($"\"{id}\"")
                    ? """{"data":{"deletePost":{"message":"Post already sent"}}}"""
                    : """{"data":{"deletePost":{"id":"x"}}}""",
                _ when q.Contains("posts(") && q.Contains("[scheduled]") => Waiting,
                _ when q.Contains("posts(") => Metrics,
                _ => $$$"""{"data":{"post":{{{Statuses.GetValueOrDefault(Between(q, "id: \""), "null")}}}}}""",
            };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }

        private string Edit(string id)
        {
            if (EditsAllowed.TryGetValue(id, out var left))
            {
                if (left == 0) return """{"data":{"editPost":{"message":"Post not found"}}}""";
                EditsAllowed[id] = left - 1;
            }
            return JsonSerializer.Serialize(new { data = new { editPost = new { post = new { id } } } });
        }

        private static string Channel(string id, string service, bool disconnected) =>
            $$"""{"id":"{{id}}","name":"foreversky","displayName":"Forever Sky","service":"{{service}}","avatar":"","isDisconnected":{{(disconnected ? "true" : "false")}},"isQueuePaused":false}""";

        private static string Between(string q, string start)
        {
            var i = q.IndexOf(start, StringComparison.Ordinal) + start.Length;
            return q[i..q.IndexOf('"', i)];
        }
    }
}
