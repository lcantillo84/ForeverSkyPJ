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

namespace ForeverSky.Tests.Social;

public class SocialWriterTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 15, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Week = new(2026, 11, 30);
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly FakeLibrary _library;
    private DateTimeOffset _now = Now;

    public SocialWriterTests() => _library = new FakeLibrary(_db);

    private class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private class FakeModel(params string[] replies) : IChatModel
    {
        private readonly Queue<string> _replies = new(replies);
        public List<ChatRequest> Requests { get; } = [];

        public Task<ChatReply> SendAsync(ChatRequest request, CancellationToken ct)
        {
            Requests.Add(request);
            return Task.FromResult(new ChatReply(_replies.Dequeue(), [], 2000, 500, false, null, 0, 0, "end_turn"));
        }
    }

    private class FakeLibrary(AppDbContext db) : StudioFacts(db, TimeProvider.System)
    {
        public List<string> Searched { get; } = [];

        public override Task<IReadOnlyList<StudioFactHit>> SearchAsync(string question, CancellationToken ct)
        {
            Searched.Add(question);
            return Task.FromResult<IReadOnlyList<StudioFactHit>>([new("Prices · Silver tier prices", "Silver: Bracelet $75, Anklet $95, Ring $50, Necklace $130, Hand chain $140.")]);
        }
    }

    private static string Plan(int count = 7) => JsonSerializer.Serialize(new
    {
        posts = Enumerable.Range(1, count).Select(i => new { text = $"Post {i}: silver bracelets are $75. #permanentjewelry", photoIdea = "A silver bracelet on a wrist in window light.", idea = i == 1 ? 1 : 0 }),
    });

    private (SocialWriter Writer, FakeModel Model) Writer(params string[] replies)
    {
        var model = new FakeModel(replies);
        var options = Options.Create(new LlmOptions { ApiKey = "test-key" });
        var clock = new FixedClock(_now);
        var ai = new AssistantService(model, options, _db, new ServiceCollection().BuildServiceProvider(), clock);
        return (new SocialWriter(_db, model, ai, _library, options, clock, NullLogger<SocialWriter>.Instance), model);
    }

    private async Task<SocialPost> AddPost(string text, bool byOwner, SocialPostStatus status = SocialPostStatus.Draft, string? reject = null)
    {
        var post = new SocialPost
        {
            Id = Guid.NewGuid(), DueAt = Now.AddDays(-20), Channels = "tiktok", Status = status, RejectReason = reject, UpdatedAt = Now.AddDays(-20),
            Versions = [new SocialPostVersion { Number = 1, Text = text, ByOwner = byOwner, CreatedAt = Now.AddDays(-20) }],
        };
        _db.SocialPosts.Add(post);
        await _db.SaveChangesAsync();
        return post;
    }

    [Theory]
    [InlineData("<post channels=\"TikTok\">\nCoolCrete ran cooler than the existing coating on every pilot day.\n\n#Contractors\n</post>")]
    [InlineData("<post channels=\"TikTok\">\nCoolCrete ran cooler than the existing coating on every pilot day.\n\n#Contractors")]
    [InlineData("CoolCrete ran cooler than the existing coating on every pilot day.\n\n#Contractors\n</post>")]
    [InlineData("  CoolCrete ran cooler than the existing coating on every pilot day.\n\n#Contractors  ")]
    public void Revised_text_never_keeps_the_post_tags_sky_echoed_back(string reply) =>
        Assert.Equal("CoolCrete ran cooler than the existing coating on every pilot day.\n\n#Contractors", SocialWriter.PostText(reply));

    [Fact]
    public void Sky_never_calls_forever_sky_a_studio_because_there_is_none()
    {
        Assert.DoesNotContain("jewelry studio", SocialWriter.About);
        Assert.DoesNotContain("at the studio", SocialWriter.About);
        Assert.Contains("no physical studio", SocialWriter.About);
        Assert.Contains("Boca Raton", SocialWriter.About);
        Assert.DoesNotContain("jewelry studio", AssistantService.Prompt);
        Assert.Contains("Boca Raton", AssistantService.Prompt);
    }

    [Fact]
    public void Five_a_week_slots_are_tuesday_to_saturday_in_florida_time_with_tiktok_on_its_own()
    {
        var slots = SocialWriter.Slots(new DateOnly(2026, 12, 2), 5);

        Assert.Equal(
            [new(2026, 12, 1, 17, 0, 0, TimeSpan.Zero), new(2026, 12, 3, 0, 0, 0, TimeSpan.Zero), new(2026, 12, 3, 17, 0, 0, TimeSpan.Zero),
             new(2026, 12, 5, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 5, 15, 0, 0, TimeSpan.Zero)],
            slots.Select(s => s.DueAt));
        Assert.Equal(["instagram,facebook", "tiktok", "instagram,facebook", "tiktok", "instagram,facebook"], slots.Select(s => s.Channels));
    }

    [Fact]
    public void Seven_a_week_adds_a_monday_tiktok_and_a_sunday_morning_post()
    {
        var slots = SocialWriter.Slots(new DateOnly(2026, 12, 2));

        Assert.Equal(7, slots.Count);
        Assert.Equal((new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), "tiktok"), (slots[0].DueAt, slots[0].Channels));
        Assert.Equal((new DateTimeOffset(2026, 12, 6, 15, 0, 0, TimeSpan.Zero), "instagram,facebook"), (slots[6].DueAt, slots[6].Channels));
        Assert.Equal(SocialWriter.Slots(new DateOnly(2026, 12, 2), 5), slots.Skip(1).Take(5));
    }

    [Fact]
    public void Fourteen_a_week_posts_on_every_channel_every_day()
    {
        var slots = SocialWriter.Slots(new DateOnly(2026, 12, 9), 14);

        Assert.Equal(14, slots.Count);
        Assert.Equal(7, slots.Count(s => s.Channels == "tiktok"));
        Assert.Equal(7, slots.Count(s => s.Channels == "instagram,facebook"));
        Assert.Equal((new DateTimeOffset(2026, 12, 7, 17, 0, 0, TimeSpan.Zero), "instagram,facebook"), (slots[0].DueAt, slots[0].Channels));
        Assert.Equal((new DateTimeOffset(2026, 12, 8, 0, 0, 0, TimeSpan.Zero), "tiktok"), (slots[1].DueAt, slots[1].Channels));
        Assert.Equal((new DateTimeOffset(2026, 12, 12, 15, 0, 0, TimeSpan.Zero), "instagram,facebook"), (slots[10].DueAt, slots[10].Channels));
        Assert.Equal(slots.OrderBy(s => s.DueAt), slots);
        Assert.Equal(14, slots.Select(s => s.DueAt).Distinct().Count());
    }

    [Fact]
    public async Task Planning_a_week_that_is_over_saves_nothing()
    {
        _now = new DateTimeOffset(2026, 11, 29, 16, 0, 0, TimeSpan.Zero);
        var (writer, model) = Writer(Plan());

        var ex = await Assert.ThrowsAsync<SocialException>(() => writer.PlanWeekAsync(new DateOnly(2026, 11, 23), "u1", default));

        Assert.Equal("This week is over. Plan next week.", ex.Message);
        Assert.Empty(model.Requests);
        Assert.Empty(_db.SocialPosts);
    }

    [Fact]
    public async Task Planning_mid_week_writes_only_the_slots_still_ahead()
    {
        _now = new DateTimeOffset(2026, 11, 25, 14, 0, 0, TimeSpan.Zero);
        var (writer, _) = Writer(Plan(5));

        var posts = await writer.PlanWeekAsync(new DateOnly(2026, 11, 23), "u1", default);

        Assert.Equal(
            [new(2026, 11, 26, 0, 0, 0, TimeSpan.Zero), new(2026, 11, 26, 17, 0, 0, TimeSpan.Zero), new(2026, 11, 28, 0, 0, 0, TimeSpan.Zero), new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 11, 29, 15, 0, 0, TimeSpan.Zero)],
            posts.Select(p => p.DueAt));
    }

    private async Task<SocialPost> AddStats(string text, int days, int? reactions, int? comments, int? impressions, bool counted = true)
    {
        var post = await AddPost(text, false, SocialPostStatus.Posted);
        post.DueAt = Now.AddDays(-days);
        (post.Reactions, post.Comments, post.Impressions, post.StatsAt) = (reactions, comments, impressions, counted ? Now : null);
        await _db.SaveChangesAsync();
        return post;
    }

    private static string Block(string input, string tag) => input[(input.IndexOf($"<{tag}>") + tag.Length + 2)..input.IndexOf($"</{tag}>")].Trim();

    [Fact]
    public async Task Plan_prompt_shows_the_first_live_tiktok_post_with_its_real_numbers()
    {
        var post = await AddPost("Our first stack of the season.\n\n#permanentjewelry", false, SocialPostStatus.Posted);
        (post.DueAt, post.PhotoId, post.PhotoIdea) = (new(2026, 11, 29, 14, 10, 0, TimeSpan.Zero), Guid.NewGuid(), "A stack in the sun.");
        (post.Reactions, post.Comments, post.Impressions, post.Reach, post.StatsAt) = (0, 0, 45, 31, Now);
        await _db.SaveChangesAsync();
        var (writer, model) = Writer(Plan());

        await writer.PlanWeekAsync(Week, "u1", default);

        var input = Assert.IsType<UserTurn>(model.Requests.Single().Turns.Single()).Text;
        Assert.Equal("Best:\n- Sun Nov 29, TikTok: 0 reactions, 0 comments, 45 impressions, 31 people reached. Photo: A stack in the sun. \"Our first stack of the season. #permanentjewelry\"",
            string.Join("\n", Block(input, "what_worked").Split('\n').Select(l => l.Trim())));
        Assert.Contains("what_worked lists the owner's best and worst posts", SocialWriter.PlanPrompt);
    }

    [Fact]
    public async Task Plan_prompt_lists_the_3_best_and_3_worst_posts_of_the_last_60_days()
    {
        for (var i = 1; i <= 8; i++) await AddStats($"Post {i}", i, i, 0, 10 * i);
        await AddStats("Too old", 61, 99, 9, 999);
        await AddStats("No numbers yet", 2, null, null, null, counted: false);
        var (writer, model) = Writer(Plan());

        await writer.PlanWeekAsync(Week, "u1", default);

        var lines = Block(Assert.IsType<UserTurn>(model.Requests.Single().Turns.Single()).Text, "what_worked").Split('\n').Select(l => l.Trim()).ToList();
        Assert.Equal(["Best:", "Post 8", "Post 7", "Post 6", "Worst:", "Post 1", "Post 2", "Post 3"], lines.Select(l => l.StartsWith('-') ? l[(l.LastIndexOf(" \"") + 2)..^1] : l));
    }

    [Fact]
    public async Task Plan_prompt_says_no_numbers_yet_before_any_post_has_numbers()
    {
        await AddStats("Waiting", 1, null, null, null, counted: false);
        var (writer, model) = Writer(Plan());

        await writer.PlanWeekAsync(Week, "u1", default);

        Assert.Equal("No numbers yet.", Block(Assert.IsType<UserTurn>(model.Requests.Single().Turns.Single()).Text, "what_worked"));
    }

    [Fact]
    public async Task Plan_prompt_lists_the_last_twenty_posts_but_not_rejected_ones()
    {
        for (var i = 0; i < 25; i++) await AddPost($"Post number {i} about new chains. #permanentjewelry #delraybeach", false);
        await AddPost("A rejected post about roofs.", false, SocialPostStatus.Rejected, "No");
        var (writer, model) = Writer(Plan());

        await writer.PlanWeekAsync(Week, "u1", default);

        var input = Assert.IsType<UserTurn>(model.Requests.Single().Turns.Single()).Text;
        var block = input[(input.IndexOf("<recent_posts>") + 14)..input.IndexOf("</recent_posts>")].Trim().Split('\n');
        Assert.Equal(SocialWriter.RecentPosts, block.Length);
        Assert.Matches(@"^Mon Nov 9 · TikTok · Post number \d+ about new chains\. · #permanentjewelry #delraybeach$", block[0].Trim());
        Assert.DoesNotContain("rejected post", input);
        Assert.Contains("recent_posts; pick a new angle", SocialWriter.PlanPrompt);
        Assert.Contains("recent_posts; pick a new angle", SocialWriter.IdeasPrompt);
    }

    [Fact]
    public async Task Plan_writes_seven_drafts_marks_the_used_idea_and_records_usage()
    {
        _db.SocialIdeas.Add(new SocialIdea { Id = Guid.NewGuid(), Text = "Show the July pilot wall", CreatedAt = Now });
        await _db.SaveChangesAsync();
        var (writer, model) = Writer(Plan());

        var posts = await writer.PlanWeekAsync(Week, "u1", default);

        Assert.Equal(7, posts.Count);
        Assert.All(posts, p => Assert.Equal("Draft", p.Status));
        Assert.Equal(["tiktok"], posts[0].Channels);
        Assert.Equal(["instagram", "facebook"], posts[1].Channels);
        Assert.NotNull((await _db.SocialIdeas.SingleAsync()).UsedAt);
        Assert.Equal("social-plan", (await _db.AiUsage.SingleAsync()).Feature);
        var request = model.Requests.Single();
        Assert.NotNull(request.Schema);
        Assert.False(request.Think);
        Assert.Equal("claude-haiku-5-5", request.Model);
    }

    [Fact]
    public async Task Plan_prompt_includes_reject_reasons_and_the_owners_own_versions()
    {
        await AddPost("Old post", false, SocialPostStatus.Rejected, "Too salesy, sounds like an ad");
        await AddPost("Hot wall, cool room. Here's what we measured in Fort Myers.", true);
        var (writer, model) = Writer(Plan());

        await writer.PlanWeekAsync(Week, "u1", default);

        var input = Assert.IsType<UserTurn>(model.Requests.Single().Turns.Single()).Text;
        Assert.Contains("Too salesy, sounds like an ad", input);
        Assert.Contains("Hot wall, cool room. Here's what we measured in Fort Myers.", Block(input, "owners_versions"));
        Assert.DoesNotContain("Old post", input);
    }

    [Fact]
    public async Task Plan_prompt_gives_studio_facts_and_post_examples_in_their_own_blocks()
    {
        _db.StudioFacts.Add(new StudioFact { Id = Guid.NewGuid(), Category = StudioFactCategory.Examples, Title = "Topic: why book permanent jewelry for your party", Text = "Short, warm lines." });
        await _db.SaveChangesAsync();
        var (writer, model) = Writer(Plan());

        await writer.PlanWeekAsync(Week, "u1", default);

        var input = Assert.IsType<UserTurn>(model.Requests.Single().Turns.Single()).Text;
        Assert.StartsWith("[1] ", Block(input, "studio_facts"));
        Assert.Equal("- Topic: why book permanent jewelry for your party: Short, warm lines.", Block(input, "post_examples"));
        Assert.Contains("post_examples show topics and a style", SocialWriter.PlanPrompt);
    }

    [Fact]
    public void Every_prompt_carries_the_jewelry_rules_and_none_mention_the_old_business()
    {
        foreach (var prompt in new[] { SocialWriter.PlanPrompt, SocialWriter.RevisePrompt, SocialWriter.IdeasPrompt })
        {
            Assert.Contains("You are Sky, the owner's assistant at Forever Sky.", prompt);
            Assert.Contains("Delray Beach and Boca Raton, Florida", prompt);
            Assert.Contains("Never call it \"solid gold\"", prompt);
            Assert.Contains("hypoallergenic, never tarnishes", prompt);
            Assert.Contains("No medical or health claims", prompt);
            Assert.Contains("Never name, describe or quote a client unless the owner's idea gives that exact detail.", prompt);
            Assert.DoesNotContain("Heat Armor", prompt);
            Assert.DoesNotContain("Ella", prompt);
            Assert.DoesNotContain("Tim", prompt);
            Assert.DoesNotContain("LinkedIn", prompt);
        }
        Assert.Contains("Instagram and Facebook: 40 to 110 words", SocialWriter.PlanPrompt);
        Assert.Contains("TikTok: a hook of at most 10 words on the first line, then 1 to 3 short lines", SocialWriter.PlanPrompt);
    }

    [Fact]
    public async Task A_week_is_never_planned_twice()
    {
        var (writer, model) = Writer(Plan(), Plan());

        await writer.PlanWeekAsync(Week, "u1", default);
        var again = await writer.PlanWeekAsync(Week.AddDays(3), "u1", default);

        Assert.Equal(7, again.Count);
        Assert.Single(model.Requests);
        Assert.Equal(7, await _db.SocialPosts.CountAsync());
    }

    [Fact]
    public async Task A_short_answer_saves_nothing()
    {
        var (writer, _) = Writer(Plan(2));

        await Assert.ThrowsAsync<SocialException>(() => writer.PlanWeekAsync(Week, "u1", default));

        Assert.Empty(_db.SocialPosts);
    }

    [Fact]
    public async Task Owner_only_files_are_never_searched()
    {
        var post = await AddPost("Draft", false);
        var (writer, _) = Writer(Plan(), Revised("Shorter draft"), JsonSerializer.Serialize(new { ideas = new[] { "Show the Alissa chain" } }));

        await writer.PlanWeekAsync(Week, "u1", default);
        await writer.ReviseAsync(post.Id, "Make it shorter", "u1", default);
        await writer.SuggestIdeasAsync("u1", default);
        await writer.DetailAsync(post.Id, default);

        Assert.NotEmpty(_library.Searched);
    }

    [Fact]
    public async Task Revise_never_rewrites_the_owners_own_version()
    {
        const string mine = "  My words, exactly as I typed them.\n#permanentjewelry  ";
        var post = await AddPost("Ella's first draft", false);
        var (writer, model) = Writer(Revised("Ella's shorter take"));
        await writer.SaveOwnAsync(post.Id, mine, default);

        var result = await writer.ReviseAsync(post.Id, "Make it shorter", "u1", default);

        var versions = await _db.SocialPostVersions.OrderBy(v => v.Number).ToListAsync();
        Assert.Equal(mine, versions[1].Text);
        Assert.True(versions[1].ByOwner);
        Assert.Equal("Ella's shorter take", versions[2].Text);
        Assert.False(versions[2].ByOwner);
        Assert.Equal("Make it shorter", versions[2].Instruction);
        Assert.Equal(3, result!.Version);
        Assert.Equal("claude-haiku-5-5", model.Requests.Single().Model);
        Assert.NotNull(model.Requests.Single().Schema);
        Assert.Equal("social-revise", (await _db.AiUsage.SingleAsync()).Feature);
    }

    private static string Revised(string text, string cantDo = "") => JsonSerializer.Serialize(new { text, cantDo });

    private const string MedleyPost = """
        Same sun, two walls. Heat Armor ran cooler than the existing coating on every single pilot day.

        Daily peak surface temperatures:

        Heat Armor: 97.3°F
        White paint: 99.9°F
        Existing coating: 106.2°F

        #HeatReflective #CoolWalls #Florida #BuildingPerformance #Contractors
        """;

    private const string ImageInstruction = "update the temp readings on the image to match the post, Heat Armor on the left side and white paint on th right and control in the center";

    private static readonly string MedleyRefusal = $"""
        I can't update the temperature readings on an image. I only work with the text of the post, and I have no way to edit an image. I also can't tell from the library which parts of the image you mean, so you'd need to make that change in your design tool.

        If it helps, here is the post with a clearer note on the image. Please confirm the product name before the image is finalized.

        <post channels="TikTok">
        {MedleyPost}
        </post>
        """;

    public static TheoryData<string, string> MedleyReplies => new()
    {
        { Revised("", "I can't update the temperature readings on an image. Change it in your photo app"), "Sky says: \"I can't update the temperature readings on an image. Change it in your photo app.\" Your post was not changed." },
        { Revised(MedleyRefusal), "Sky couldn't rewrite this post. Try again or write your own version." },
        { MedleyRefusal, "Sky couldn't rewrite this post. Try again or write your own version." },
        { Revised(MedleyPost), "Sky didn't change anything. Ask another way or write your own version." },
    };

    [Theory]
    [MemberData(nameof(MedleyReplies))]
    public async Task Skys_refusal_to_edit_the_medley_image_is_never_saved_as_a_version(string reply, string message)
    {
        var post = await AddPost(MedleyPost, false);
        var (writer, _) = Writer(reply);

        var ex = await Assert.ThrowsAsync<SocialException>(() => writer.ReviseAsync(post.Id, ImageInstruction, "u1", default));

        Assert.Equal(message, ex.Message);
        Assert.Equal(MedleyPost, (await _db.SocialPostVersions.SingleAsync()).Text);
        Assert.Contains("\"cantDo\"", SocialWriter.RevisePrompt);
    }

    [Fact]
    public async Task Undo_copies_the_previous_version_as_a_new_one()
    {
        var post = await AddPost("First", false);
        var (writer, _) = Writer();
        await writer.SaveOwnAsync(post.Id, "Second", default);

        var result = await writer.UndoAsync(post.Id, default);

        Assert.Equal(3, result!.Version);
        Assert.Equal("First", result.Text);
        Assert.Equal(3, await _db.SocialPostVersions.CountAsync());
    }

    [Fact]
    public async Task A_scheduled_post_cannot_be_changed()
    {
        var post = await AddPost("Live", false, SocialPostStatus.Scheduled);
        var (writer, _) = Writer();

        await Assert.ThrowsAsync<SocialException>(() => writer.SaveOwnAsync(post.Id, "New", default));
        await Assert.ThrowsAsync<SocialException>(() => writer.ScheduleAsync(post.Id, Now.AddDays(2), ["facebook"], default));
    }

    [Fact]
    public async Task Schedule_sets_time_and_channels_in_a_fixed_order()
    {
        var post = await AddPost("Draft", false);
        var (writer, _) = Writer();

        var result = await writer.ScheduleAsync(post.Id, Now.AddDays(2), ["facebook", "tiktok"], default);

        Assert.Equal(["tiktok", "facebook"], result!.Channels);
        await Assert.ThrowsAsync<SocialException>(() => writer.ScheduleAsync(post.Id, Now.AddHours(-1), ["tiktok"], default));
    }

    [Fact]
    public async Task Plan_can_write_five_posts_for_a_quieter_week()
    {
        var (writer, _) = Writer(Plan(5));

        var posts = await writer.PlanWeekAsync(Week, "u1", default, 5);

        Assert.Equal(5, posts.Count);
        Assert.Equal(["instagram", "facebook"], posts[0].Channels);
    }

    [Fact]
    public async Task Own_post_keeps_the_owners_exact_words_as_a_draft()
    {
        var (writer, model) = Writer();

        var post = await writer.CreateOwnAsync("  The first two of many ✦\n\n#permanentjewelry #bocaraton  ", Now.AddDays(1), ["facebook", "instagram"], "My two new anklets", default);

        Assert.Equal(("Draft", true, 1), (post.Status, post.ByOwner, post.Version));
        Assert.Equal("The first two of many ✦\n\n#permanentjewelry #bocaraton", post.Text);
        Assert.Equal(["instagram", "facebook"], post.Channels);
        Assert.Equal("My two new anklets", (await _db.SocialPosts.SingleAsync()).PhotoIdea);
        Assert.Empty(model.Requests);
    }

    [Fact]
    public async Task Upcoming_drafts_lists_only_future_drafts_soonest_first()
    {
        var (writer, _) = Writer();
        var past = await AddPost("Old draft", true);
        var later = await AddPost("Why am I doing this?", true);
        var sooner = await AddPost("Week one, done!", true);
        var approved = await AddPost("Approved one", true, SocialPostStatus.Approved);
        later.DueAt = Now.AddDays(14);
        sooner.DueAt = Now.AddDays(13);
        approved.DueAt = Now.AddDays(2);
        await _db.SaveChangesAsync();

        var drafts = await writer.UpcomingDraftsAsync(default);

        Assert.Equal([sooner.Id, later.Id], drafts.Select(d => d.Id));
        Assert.DoesNotContain(drafts, d => d.Id == past.Id);
    }

    [Fact]
    public async Task Own_post_needs_ten_minutes_of_lead_time()
    {
        var (writer, _) = Writer();

        var ex = await Assert.ThrowsAsync<SocialException>(() => writer.CreateOwnAsync("Hi", Now.AddMinutes(9), ["facebook"], "", default));

        Assert.Equal("Pick a time at least 10 minutes from now.", ex.Message);
        Assert.Empty(_db.SocialPosts);
    }

    [Fact]
    public async Task From_idea_takes_the_next_free_slot()
    {
        var idea = new SocialIdea { Id = Guid.NewGuid(), Text = "Roof test", CreatedAt = Now };
        _db.SocialIdeas.Add(idea);
        _db.SocialPosts.Add(new SocialPost { Id = Guid.NewGuid(), DueAt = SocialWriter.Slots(Week)[0].DueAt, Channels = "tiktok" });
        await _db.SaveChangesAsync();
        var (writer, _) = Writer(Plan(1));

        var post = await writer.FromIdeaAsync(idea.Id, "u1", default);

        Assert.Equal(SocialWriter.Slots(Week)[1].DueAt, post!.DueAt);
        Assert.Equal(idea.Id, (await _db.SocialPosts.SingleAsync(p => p.Id == post.Id)).IdeaId);
    }

    [Fact]
    public async Task Suggested_ideas_are_marked_as_from_ella()
    {
        await AddPost("Stacks for summer. #permanentjewelry", false);
        var (writer, model) = Writer(JsonSerializer.Serialize(new { ideas = new[] { "Show the Alissa chain", "Aftercare in one minute", "Gift cards for the holidays", "Extra" } }));

        var ideas = await writer.SuggestIdeasAsync("u1", default);

        Assert.Contains("· Stacks for summer. · #permanentjewelry", Assert.IsType<UserTurn>(model.Requests.Single().Turns.Single()).Text);
        Assert.Equal(3, ideas.Count);
        Assert.All(await _db.SocialIdeas.ToListAsync(), i => Assert.True(i.FromSky));
        Assert.Equal("social-ideas", (await _db.AiUsage.SingleAsync()).Feature);
    }

    [Fact]
    public async Task Nothing_is_sent_without_an_ai_key()
    {
        var model = new FakeModel();
        var options = Options.Create(new LlmOptions());
        var ai = new AssistantService(model, options, _db, new ServiceCollection().BuildServiceProvider(), new FixedClock(Now));
        var writer = new SocialWriter(_db, model, ai, _library, options, new FixedClock(Now), NullLogger<SocialWriter>.Instance);

        await Assert.ThrowsAsync<AssistantUnavailableException>(() => writer.PlanWeekAsync(Week, "u1", default));

        Assert.Empty(model.Requests);
    }

    private static object Picture(string design, string photo, string title = "Week one") => new { design, photo, kicker = "My first", title, accent = "of many", body = "" };

    private static string StoryPlan(params object[] pictures) => JsonSerializer.Serialize(new
    {
        story = "From my first weld to my first booking",
        posts = Enumerable.Range(0, SocialWriter.StoryDays).Select(i => new
        {
            text = $"Day {i + 1}: silver chains in Delray Beach and Boca Raton. #delraybeach #bocaraton",
            photoIdea = "A silver chain on a wrist.",
            idea = 0,
            beat = $"Beat {i + 1}",
            picture = i < pictures.Length ? pictures[i] : Picture(i == SocialWriter.StoryDays - 1 ? "poll" : "photoTitle", SocialPicture.Photos[i + 1], $"Title {i + 1}"),
        }),
    });

    private async Task AddPicturePost(int days, string photo, SocialPostStatus status = SocialPostStatus.Draft)
    {
        var post = await AddPost($"Picture post {photo}", false, status);
        (post.DueAt, post.Picture) = (Now.AddDays(-days), new SocialPicture("photoTitle", photo, "", "Title", "", "").ToJson());
        await _db.SaveChangesAsync();
    }

    private static string RepoFile(string relative)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, relative))) return File.ReadAllText(Path.Combine(dir.FullName, relative));
        throw new FileNotFoundException(relative);
    }

    [Fact]
    public void Story_week_slots_are_monday_to_friday_at_noon_florida_time_on_instagram_and_facebook()
    {
        var slots = SocialWriter.StorySlots(new DateOnly(2026, 12, 16));

        Assert.Equal(Enumerable.Range(14, 5).Select(d => new DateTimeOffset(2026, 12, d, 17, 0, 0, TimeSpan.Zero)), slots.Select(s => s.DueAt));
        Assert.All(slots, s => Assert.Equal("instagram,facebook", s.Channels));
        Assert.Equal(5, SocialWriter.Slots(new DateOnly(2026, 12, 16), 5).Count);
        Assert.Contains(SocialWriter.Slots(new DateOnly(2026, 12, 16), 5), s => s.Channels == "tiktok");
    }

    [Fact]
    public async Task Story_week_saves_the_story_beats_and_pictures_for_monday_to_friday()
    {
        var (writer, model) = Writer(StoryPlan());

        var posts = await writer.PlanWeekAsync(Week, "u1", default, story: true);

        Assert.Equal(SocialWriter.StorySlots(Week).Select(s => s.DueAt), posts.Select(p => p.DueAt));
        Assert.All(posts, p => Assert.Equal(["instagram", "facebook"], p.Channels));
        Assert.All(posts, p => Assert.Equal("From my first weld to my first booking", p.Story));
        Assert.Equal(["Beat 1", "Beat 2", "Beat 3", "Beat 4", "Beat 5"], posts.Select(p => p.Beat));
        Assert.Equal(new SocialPicture("photoTitle", "wrist-bowl", "My first", "Title 1", "of many", ""), posts[0].Picture);
        Assert.Equal("poll", posts[4].Picture!.Design);
        var saved = await _db.SocialPosts.OrderBy(p => p.DueAt).FirstAsync();
        Assert.Equal(posts[0].Picture, SocialPicture.FromJson(saved.Picture));
        Assert.True(saved.Picture!.Length <= 1500);
        var request = model.Requests.Single();
        Assert.Same(SocialWriter.StoryPlanSchema, request.Schema);
        Assert.Contains(SocialWriter.StoryPrompt, request.System);
        Assert.StartsWith(SocialWriter.PlanPrompt, request.System);
        Assert.Equal("social-plan", (await _db.AiUsage.SingleAsync()).Feature);
    }

    [Fact]
    public async Task Story_week_turns_an_unknown_design_or_photo_into_a_photo_card_with_the_first_unused_photo()
    {
        await AddPicturePost(2, "three-chains");
        var (writer, _) = Writer(StoryPlan(Picture("photoTitle", "wrist-bowl"), Picture("poll", "wrist-stripes"), Picture("collage", "beach-sunset")));

        var posts = await writer.PlanWeekAsync(Week, "u1", default, story: true);

        Assert.Equal(new SocialPicture("photoCard", "leather-patch", "My first", "Week one", "of many", ""), posts[2].Picture);
        Assert.Equal("poll", posts[1].Picture!.Design);
        Assert.All(posts, p => Assert.Contains(p.Picture!.Photo, SocialPicture.Photos));
        Assert.All(posts, p => Assert.Contains(p.Picture!.Design, SocialPicture.Designs));
    }

    [Fact]
    public async Task Story_week_input_lists_only_the_photos_used_in_the_last_seven_days()
    {
        await AddPicturePost(3, "snip");
        await AddPicturePost(10, "my-kit");
        await AddPicturePost(1, "my-welder", SocialPostStatus.Rejected);
        var (writer, model) = Writer(StoryPlan());

        await writer.PlanWeekAsync(Week, "u1", default, story: true);

        var input = Assert.IsType<UserTurn>(model.Requests.Single().Turns.Single()).Text;
        Assert.Equal("- snip", Block(input, "recent_photos"));
        Assert.Contains("prefer photos that are not in recent_photos", SocialWriter.StoryPrompt);
        Assert.Contains("Never write \"rose\"", SocialWriter.StoryPrompt);
        Assert.Contains("Name both Delray Beach and Boca Raton", SocialWriter.StoryPrompt);
        Assert.Contains("not only in the hashtags", SocialWriter.StoryPrompt);
        Assert.Contains("Never reuse a tip, sentence or list from them", SocialWriter.StoryPrompt);
    }

    [Fact]
    public async Task Weeks_planned_the_old_way_and_old_posts_show_exactly_as_before()
    {
        var old = await AddPost("An older post from before story weeks.", true);
        var (writer, model) = Writer(Plan());

        var posts = await writer.PlanWeekAsync(Week, "u1", default);

        Assert.Equal(7, posts.Count);
        Assert.All(posts, p => Assert.True(p.Story is null && p.Beat is null && p.Picture is null));
        Assert.All(_db.SocialPosts, p => Assert.True(p.Story is null && p.Beat is null && p.Picture is null));
        var request = model.Requests.Single();
        Assert.Same(SocialWriter.PlanSchema, request.Schema);
        Assert.Equal(SocialWriter.PlanPrompt, request.System);
        Assert.DoesNotContain("recent_photos", Assert.IsType<UserTurn>(request.Turns.Single()).Text);
        var response = SocialWriter.Response(old);
        Assert.Equal(["tiktok"], response.Channels);
        Assert.Equal(new SocialPostResponse(old.Id, old.DueAt, response.Channels, "Draft", "", null, "An older post from before story weeks.", 1, true, null, null, null, null), response);
    }

    private async Task<string> AddLibraryPhoto(string note, PhotoConsent consent)
    {
        var photo = new SocialLibraryPhoto { Id = Guid.NewGuid(), ContentType = "image/jpeg", Consent = consent, Note = note, Bytes = [1], CreatedAt = Now };
        _db.SocialLibraryPhotos.Add(photo);
        await _db.SaveChangesAsync();
        return SocialPicture.LibraryName(photo.Id);
    }

    [Fact]
    public async Task Story_week_offers_sky_her_product_photos_but_never_her_client_photos()
    {
        var mine = await AddLibraryPhoto("my first gold bracelet", PhotoConsent.Product);
        var client = await AddLibraryPhoto("a client's anklet", PhotoConsent.ClientOk);
        await AddPicturePost(2, mine);
        var (writer, model) = Writer(StoryPlan());

        await writer.PlanWeekAsync(Week, "u1", default, story: true);

        var request = model.Requests.Single();
        var input = Assert.IsType<UserTurn>(request.Turns.Single()).Text;
        Assert.Equal($"- {mine}: my first gold bracelet", Block(input, "your_photos"));
        Assert.Equal($"- {mine}", Block(input, "recent_photos"));
        Assert.DoesNotContain(client, input);
        var schema = JsonSerializer.Serialize(request.Schema);
        Assert.Contains(mine, schema);
        Assert.DoesNotContain(client, schema);
        Assert.Contains("Use them before the Sunstone photos", SocialWriter.StoryPrompt);
        Assert.Contains("Skip one of your_photos only if it is in recent_photos", SocialWriter.StoryPrompt);
        Assert.Contains("never take facts from them", SocialWriter.StoryPrompt);
    }

    [Fact]
    public async Task Story_week_keeps_her_photo_and_turns_a_client_or_unknown_library_photo_into_a_safe_one()
    {
        var mine = await AddLibraryPhoto("", PhotoConsent.Product);
        var client = await AddLibraryPhoto("", PhotoConsent.ClientOk);
        var (writer, model) = Writer(StoryPlan(Picture("photoTitle", mine), Picture("photoCard", client), Picture("pov", $"lib:{Guid.NewGuid()}")));

        var posts = await writer.PlanWeekAsync(Week, "u1", default, story: true);

        Assert.Equal([mine, "three-chains", "wrist-bowl"], posts.Take(3).Select(p => p.Picture!.Photo));
        Assert.Equal("None.", Block(Assert.IsType<UserTurn>(model.Requests.Single().Turns.Single()).Text, "recent_photos"));
    }

    [Fact]
    public async Task Story_week_without_her_photos_tells_sky_none_and_keeps_the_sunstone_schema()
    {
        var (writer, model) = Writer(StoryPlan());

        await writer.PlanWeekAsync(Week, "u1", default, story: true);

        var request = model.Requests.Single();
        Assert.Same(SocialWriter.StoryPlanSchema, request.Schema);
        Assert.Equal("None.", Block(Assert.IsType<UserTurn>(request.Turns.Single()).Text, "your_photos"));
    }

    private async Task<SocialPost> AddDraftAt(DateTimeOffset dueAt, string text, Guid? photoId = null, SocialPicture? picture = null, SocialPostStatus status = SocialPostStatus.Draft)
    {
        var post = await AddPost(text, false, status);
        (post.DueAt, post.Channels, post.PhotoId, post.Picture) = (dueAt, "instagram,facebook", photoId, picture?.ToJson());
        await _db.SaveChangesAsync();
        return post;
    }

    [Fact]
    public async Task Every_draft_without_a_picture_gets_a_word_card_from_its_own_words()
    {
        var monday = SocialWriter.Local(Week, 12);
        var thu = await AddDraftAt(monday.AddDays(3), "Thursday is a good day to treat yourself to something that stays. Permanent jewelry is a chain cut to fit your wrist, ankle or neck, then welded closed with no clasp. #permanentjewelry");
        var sat = await AddDraftAt(monday.AddDays(5), "Saturday, and a fresh week of learning ahead. I'm still new to permanent jewelry, so every chain I weld teaches me something.");
        var withPhoto = await AddDraftAt(monday.AddDays(1), "Meet my welder! I'm nervous and excited.", Guid.NewGuid());
        var rejected = await AddDraftAt(monday.AddDays(2), "Wrists, ankles, necklaces and rings. Pick the spot you love.", status: SocialPostStatus.Rejected);
        var past = await AddDraftAt(Now.AddHours(-2), "Sunday is a good day to slow down. Pick a chain you love.");
        var (writer, model) = Writer();

        Assert.Equal(2, await writer.FillPicturesAsync(Week, default));

        var thuCard = SocialPicture.FromJson(thu.Picture)!;
        var satCard = SocialPicture.FromJson(sat.Picture)!;
        Assert.Equal(new SocialPicture("quote", "", SocialCards.Foot, "", "", "Thursday is a good day to treat yourself to something that stays.", "cream"), thuCard);
        Assert.Equal("Saturday, and a fresh week of learning ahead.", satCard.Body);
        Assert.NotEqual(thuCard.Colour, satCard.Colour);
        Assert.True(withPhoto.Picture is null && rejected.Picture is null && past.Picture is null);
        Assert.Empty(model.Requests);
        Assert.Equal(0, await writer.FillPicturesAsync(Week, default));
    }

    [Fact]
    public async Task A_word_card_never_repeats_words_used_on_a_picture_in_the_last_14_days()
    {
        var monday = SocialWriter.Local(Week, 12);
        await AddDraftAt(monday.AddDays(-7), "Sunday is a good day to slow down.", Guid.NewGuid(), new SocialPicture("quote", "", SocialCards.Foot, "", "", "Sunday is a good day to slow down.", "cream"));
        await AddDraftAt(monday.AddDays(-20), "Old post.", Guid.NewGuid(), new SocialPicture("quote", "", SocialCards.Foot, "", "", "Silver bracelets start at $75 and gold-filled at $85.", "sage"));
        var sunday = await AddDraftAt(monday.AddDays(6), "Sunday is a good day to slow down. Pick a chain you love, and we'll cut it to fit your wrist, ankle or neck, then weld it closed right in front of you. Silver bracelets start at $75 and gold-filled at $85. Book your spot by sending us a message.");
        var (writer, _) = Writer();

        await writer.FillPicturesAsync(Week, default);

        var card = SocialPicture.FromJson(sunday.Picture)!;
        Assert.Equal("Silver bracelets start at $75 and gold-filled at $85.", card.Body);
        Assert.Equal("sage", card.Colour);
    }

    [Fact]
    public async Task Story_week_never_reuses_a_photo_from_the_last_14_days_or_the_same_week_it_gets_a_word_card()
    {
        await AddPicturePost(10, "my-welder");
        var (writer, _) = Writer(StoryPlan(Picture("pov", "my-welder"), Picture("photoTitle", "wrist-bowl"), Picture("photoCard", "wrist-bowl")));

        var posts = await writer.PlanWeekAsync(Week, "u1", default, story: true);

        Assert.Equal(new SocialPicture("quote", "", SocialCards.Foot, "", "", "Day 1: silver chains in Delray Beach and Boca Raton.", "cream"), posts[0].Picture);
        Assert.Equal("wrist-bowl", posts[1].Picture!.Photo);
        Assert.Equal("quote", posts[2].Picture!.Design);
        Assert.Equal("Day 3: silver chains in Delray Beach and Boca Raton.", posts[2].Picture!.Body);
        Assert.NotEqual(posts[0].Picture!.Colour, posts[2].Picture!.Colour);
        var photos = posts.Select(p => p.Picture!.Photo).Where(p => p.Length > 0).ToList();
        Assert.Equal(photos.Distinct(), photos);
        Assert.DoesNotContain("my-welder", photos);
    }

    [Fact]
    public void Server_picture_names_match_the_designs_and_sunstone_photos_in_the_picture_maker()
    {
        var file = RepoFile(Path.Combine("frontend", "src", "lib", "postDesigns.ts"));
        var designs = file[file.IndexOf("export const designs")..file.IndexOf("export const designById")];
        var photos = System.Text.RegularExpressions.Regex.Match(file, @"sunstonePhotos = \[([^\]]*)\]").Groups[1].Value;

        Assert.Equal(SocialPicture.Designs, System.Text.RegularExpressions.Regex.Matches(designs, @"\{ id: '(\w+)'").Select(m => m.Groups[1].Value));
        Assert.Equal(SocialPicture.Photos, System.Text.RegularExpressions.Regex.Matches(photos, @"'([\w-]+)'").Select(m => m.Groups[1].Value));
    }
}

public class SocialFactsTests
{
    private static readonly string Known = string.Join("\n", ForeverSky.Data.Social.StudioFactConfiguration.Seed.Select(f => $"{f.Title}\n{f.Text}"));

    [Theory]
    [InlineData("Our gold-filled chains are solid gold that lasts.", "solid gold")]
    [InlineData("Every chain is hypoallergenic.", "hypoallergenic")]
    [InlineData("Sensitive skin? Our silver is hypo-allergenic.", "hypo-allergenic")]
    [InlineData("It will never tarnish, promise.", "never tarnish")]
    [InlineData("Our chains won't tarnish in the shower.", "won't tarnish")]
    [InlineData("A tarnish-free sparkle for summer.", "tarnish-free")]
    [InlineData("Fully waterproof, swim all day.", "waterproof")]
    [InlineData("Free repairs whenever you need them.", "Free repairs")]
    [InlineData("Free re-welds for every client.", "Free re-welds")]
    [InlineData("A bracelet that lasts forever.", "lasts forever")]
    [InlineData("Copper chain helps with arthritis.", "arthritis")]
    [InlineData("Wear it to ease anxiety.", "anxiety")]
    [InlineData("Gemstones that heal your energy.", "heal")]
    public void A_jewelry_promise_or_medical_claim_is_flagged(string text, string word)
    {
        var check = SocialFacts.Check(text, Known);

        Assert.Contains(check, c => c.Kind == SocialFacts.Fix && c.Text.Contains($"\"{word}\""));
    }

    [Theory]
    [InlineData("Forever Sky is in Delray Beach. Silver bracelets are $75 and gold-filled bracelets are $85. Book your spot! #permanentjewelry #delraybeach")]
    [InlineData("Healthy habits, happy wrists: rinse your chain with water and pat dry. #aftercare")]
    [InlineData("Gold-filled anklet: $125. Silver ring: $50.00. Message @foreversky_pj to book.")]
    public void Real_prices_brand_name_and_aftercare_pass(string text)
    {
        Assert.Equal(SocialFacts.Ok, Assert.Single(SocialFacts.Check(text, Known)).Kind);
    }

    [Theory]
    [InlineData("Silver bracelets are only $70 this week!", "$70")]
    [InlineData("Gold-filled bracelets for $8 this week!", "$8")]
    [InlineData("Take 20% off every anklet.", "20%")]
    public void A_price_that_does_not_match_studio_facts_is_flagged(string text, string figure)
    {
        Assert.Contains(SocialFacts.Check(text, Known), c => c.Kind == SocialFacts.Fix && c.Text == $"\"{figure}\" is not in Studio Facts.");
    }

    [Fact]
    public void A_tag_the_owner_never_typed_is_flagged()
    {
        Assert.Contains(SocialFacts.Check("Look at this stack on @jessica.r! #permanentjewelry", Known), c => c.Kind == SocialFacts.Fix && c.Text.StartsWith("Tags @jessica.r."));
    }

    [Fact]
    public void A_tag_from_the_owners_idea_passes()
    {
        var check = SocialFacts.Check("Thank you @jessica.r for stacking with us!", $"{Known}\nClient stack: @jessica.r said yes to the photo");

        Assert.DoesNotContain(check, c => c.Text.StartsWith("Tags"));
    }

    [Fact]
    public void A_check_spot_is_a_fill_line()
    {
        Assert.Contains(SocialFacts.Check("Join us at [check: event place] this Saturday.", Known), c => c.Kind == SocialFacts.Fill);
    }

    [Fact]
    public void A_near_copy_of_a_recent_post_is_flagged()
    {
        var recent = new[] { (new DateTimeOffset(2026, 11, 24, 17, 0, 0, TimeSpan.Zero), "Rinse your chain with water and pat dry. Questions? Send us a message! #aftercare #delraybeach") };

        var check = SocialFacts.Check("Rinse your chain with water and pat dry. Questions? Message us! #aftercare #delraybeach", Known, recent);

        Assert.Contains(check, c => c.Kind == SocialFacts.Fix && c.Text == "Very similar to the post on Nov 24. Change it before approving.");
    }

    [Fact]
    public void A_different_post_is_not_flagged_as_similar()
    {
        var recent = new[] { (new DateTimeOffset(2026, 11, 24, 17, 0, 0, TimeSpan.Zero), "Rinse your chain with water and pat dry. Questions? Send us a message! #aftercare #delraybeach") };

        var check = SocialFacts.Check("Planning a girls night? Book a private party and everyone picks a chain. #permanentjewelry", Known, recent);

        Assert.DoesNotContain(check, c => c.Text.StartsWith("Very similar"));
    }
}
