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

    private class FakeLibrary(AppDbContext db) : StudioFacts(db)
    {
        public List<string> Searched { get; } = [];

        public override Task<IReadOnlyList<StudioFactHit>> SearchAsync(string question, CancellationToken ct)
        {
            Searched.Add(question);
            return Task.FromResult<IReadOnlyList<StudioFactHit>>([new("public/pilot-results.md", "Coated walls were 18°F cooler than bare walls in the July pilot.")]);
        }
    }

    private static string Plan(int count = 5) => JsonSerializer.Serialize(new
    {
        posts = Enumerable.Range(1, count).Select(i => new { text = $"Post {i}: coated walls were 18°F cooler. #HeatArmor", photoIdea = "A thermometer on a coated wall.", idea = i == 1 ? 1 : 0 }),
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
            Id = Guid.NewGuid(), DueAt = Now.AddDays(-20), Channels = "linkedin", Status = status, RejectReason = reject, UpdatedAt = Now.AddDays(-20),
            Versions = [new SocialPostVersion { Number = 1, Text = text, ByOwner = byOwner, CreatedAt = Now.AddDays(-20) }],
        };
        _db.SocialPosts.Add(post);
        await _db.SaveChangesAsync();
        return post;
    }

    [Theory]
    [InlineData("<post channels=\"LinkedIn\">\nCoolCrete ran cooler than the existing coating on every pilot day.\n\n#Contractors\n</post>")]
    [InlineData("<post channels=\"LinkedIn\">\nCoolCrete ran cooler than the existing coating on every pilot day.\n\n#Contractors")]
    [InlineData("CoolCrete ran cooler than the existing coating on every pilot day.\n\n#Contractors\n</post>")]
    [InlineData("  CoolCrete ran cooler than the existing coating on every pilot day.\n\n#Contractors  ")]
    public void Revised_text_never_keeps_the_post_tags_ella_echoed_back(string reply) =>
        Assert.Equal("CoolCrete ran cooler than the existing coating on every pilot day.\n\n#Contractors", SocialWriter.PostText(reply));

    [Fact]
    public void Week_slots_are_tuesday_to_thursday_in_florida_time()
    {
        var slots = SocialWriter.Slots(new DateOnly(2026, 12, 2));

        Assert.Equal(
            [new(2026, 12, 1, 15, 0, 0, TimeSpan.Zero), new(2026, 12, 1, 17, 0, 0, TimeSpan.Zero), new(2026, 12, 2, 17, 0, 0, TimeSpan.Zero),
             new(2026, 12, 3, 17, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 3, 21, 0, 0, TimeSpan.Zero)],
            slots.Select(s => s.DueAt));
        Assert.Equal(["linkedin", "instagram,facebook", "instagram,facebook", "instagram,facebook", "linkedin"], slots.Select(s => s.Channels));
    }

    [Fact]
    public async Task Planning_a_week_that_is_over_saves_nothing()
    {
        _now = new DateTimeOffset(2026, 11, 29, 14, 0, 0, TimeSpan.Zero);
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
        var (writer, _) = Writer(Plan(3));

        var posts = await writer.PlanWeekAsync(new DateOnly(2026, 11, 23), "u1", default);

        Assert.Equal(
            [new(2026, 11, 25, 17, 0, 0, TimeSpan.Zero), new(2026, 11, 26, 17, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 11, 26, 21, 0, 0, TimeSpan.Zero)],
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
    public async Task Plan_prompt_shows_the_first_live_linkedin_post_with_its_real_numbers()
    {
        var post = await AddPost("Coated walls ran cooler in our July pilot.\n\n#HeatArmor", false, SocialPostStatus.Posted);
        (post.DueAt, post.PhotoId, post.PhotoIdea) = (new(2026, 11, 29, 14, 10, 0, TimeSpan.Zero), Guid.NewGuid(), "A coated wall in the sun.");
        (post.Reactions, post.Comments, post.Impressions, post.Reach, post.StatsAt) = (0, 0, 45, 31, Now);
        await _db.SaveChangesAsync();
        var (writer, model) = Writer(Plan());

        await writer.PlanWeekAsync(Week, "u1", default);

        var input = Assert.IsType<UserTurn>(model.Requests.Single().Turns.Single()).Text;
        Assert.Equal("Best:\n- Sun Nov 29, LinkedIn: 0 reactions, 0 comments, 45 impressions, 31 people reached. Photo: A coated wall in the sun. \"Coated walls ran cooler in our July pilot. #HeatArmor\"",
            string.Join("\n", Block(input, "what_worked").Split('\n').Select(l => l.Trim())));
        Assert.Contains("what_worked lists Tim's best and worst posts", SocialWriter.PlanPrompt);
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
        for (var i = 0; i < 25; i++) await AddPost($"Post number {i} about cooler walls. #HeatArmor #Florida", false);
        await AddPost("A rejected post about roofs.", false, SocialPostStatus.Rejected, "No");
        var (writer, model) = Writer(Plan());

        await writer.PlanWeekAsync(Week, "u1", default);

        var input = Assert.IsType<UserTurn>(model.Requests.Single().Turns.Single()).Text;
        var block = input[(input.IndexOf("<recent_posts>") + 14)..input.IndexOf("</recent_posts>")].Trim().Split('\n');
        Assert.Equal(SocialWriter.RecentPosts, block.Length);
        Assert.Matches(@"^Mon Nov 9 · LinkedIn · Post number \d+ about cooler walls\. · #HeatArmor #Florida$", block[0].Trim());
        Assert.DoesNotContain("rejected post", input);
        Assert.Contains("recent_posts; pick a new angle", SocialWriter.PlanPrompt);
        Assert.Contains("recent_posts; pick a new angle", SocialWriter.IdeasPrompt);
    }

    [Fact]
    public async Task Plan_writes_five_drafts_marks_the_used_idea_and_records_usage()
    {
        _db.SocialIdeas.Add(new SocialIdea { Id = Guid.NewGuid(), Text = "Show the July pilot wall", CreatedAt = Now });
        await _db.SaveChangesAsync();
        var (writer, model) = Writer(Plan());

        var posts = await writer.PlanWeekAsync(Week, "u1", default);

        Assert.Equal(5, posts.Count);
        Assert.All(posts, p => Assert.Equal("Draft", p.Status));
        Assert.Equal(["linkedin"], posts[0].Channels);
        Assert.NotNull((await _db.SocialIdeas.SingleAsync()).UsedAt);
        Assert.Equal("social-plan", (await _db.AiUsage.SingleAsync()).Feature);
        var request = model.Requests.Single();
        Assert.NotNull(request.Schema);
        Assert.False(request.Think);
        Assert.Equal("claude-sonnet-5-5", request.Model);
    }

    [Fact]
    public async Task Plan_prompt_includes_reject_reasons_and_tims_own_versions()
    {
        await AddPost("Old post", false, SocialPostStatus.Rejected, "Too salesy, sounds like an ad");
        await AddPost("Hot wall, cool room. Here's what we measured in Fort Myers.", true);
        var (writer, model) = Writer(Plan());

        await writer.PlanWeekAsync(Week, "u1", default);

        var input = Assert.IsType<UserTurn>(model.Requests.Single().Turns.Single()).Text;
        Assert.Contains("Too salesy, sounds like an ad", input);
        Assert.Contains("Hot wall, cool room. Here's what we measured in Fort Myers.", input);
        Assert.DoesNotContain("Old post", input);
    }

    [Fact]
    public async Task A_week_is_never_planned_twice()
    {
        var (writer, model) = Writer(Plan(), Plan());

        await writer.PlanWeekAsync(Week, "u1", default);
        var again = await writer.PlanWeekAsync(Week.AddDays(3), "u1", default);

        Assert.Equal(5, again.Count);
        Assert.Single(model.Requests);
        Assert.Equal(5, await _db.SocialPosts.CountAsync());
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
        var (writer, _) = Writer(Plan(), Revised("Shorter draft"), JsonSerializer.Serialize(new { ideas = new[] { "Show the 18°F gap" } }));

        await writer.PlanWeekAsync(Week, "u1", default);
        await writer.ReviseAsync(post.Id, "Make it shorter", "u1", default);
        await writer.SuggestIdeasAsync("u1", default);
        await writer.DetailAsync(post.Id, default);

        Assert.NotEmpty(_library.Searched);
    }

    [Fact]
    public async Task Revise_never_rewrites_tims_own_version()
    {
        const string mine = "  My words, exactly as I typed them.\n#HeatArmor  ";
        var post = await AddPost("Ella's first draft", false);
        var (writer, model) = Writer(Revised("Ella's shorter take"));
        await writer.SaveOwnAsync(post.Id, mine, null, default);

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

        <post channels="LinkedIn">
        {MedleyPost}
        </post>
        """;

    public static TheoryData<string, string> MedleyReplies => new()
    {
        { Revised("", "I can't update the temperature readings on an image. Change it in your photo app"), "Ella says: \"I can't update the temperature readings on an image. Change it in your photo app.\" Your post was not changed." },
        { Revised(MedleyRefusal), "Ella couldn't rewrite this post. Try again or write your own version." },
        { MedleyRefusal, "Ella couldn't rewrite this post. Try again or write your own version." },
        { Revised(MedleyPost), "Ella didn't change anything. Ask another way or write your own version." },
    };

    [Theory]
    [MemberData(nameof(MedleyReplies))]
    public async Task Ellas_refusal_to_edit_the_medley_image_is_never_saved_as_a_version(string reply, string message)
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
        await writer.SaveOwnAsync(post.Id, "Second", null, default);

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

        await Assert.ThrowsAsync<SocialException>(() => writer.SaveOwnAsync(post.Id, "New", null, default));
        await Assert.ThrowsAsync<SocialException>(() => writer.ScheduleAsync(post.Id, Now.AddDays(2), ["facebook"], default));
    }

    [Fact]
    public async Task Schedule_sets_time_and_channels_in_a_fixed_order()
    {
        var post = await AddPost("Draft", false);
        var (writer, _) = Writer();

        var result = await writer.ScheduleAsync(post.Id, Now.AddDays(2), ["facebook", "linkedin"], default);

        Assert.Equal(["linkedin", "facebook"], result!.Channels);
        await Assert.ThrowsAsync<SocialException>(() => writer.ScheduleAsync(post.Id, Now.AddHours(-1), ["linkedin"], default));
    }

    [Fact]
    public async Task From_idea_takes_the_next_free_slot()
    {
        var idea = new SocialIdea { Id = Guid.NewGuid(), Text = "Roof test", CreatedAt = Now };
        _db.SocialIdeas.Add(idea);
        _db.SocialPosts.Add(new SocialPost { Id = Guid.NewGuid(), DueAt = SocialWriter.Slots(Week)[0].DueAt, Channels = "linkedin" });
        await _db.SaveChangesAsync();
        var (writer, _) = Writer(Plan(1));

        var post = await writer.FromIdeaAsync(idea.Id, "u1", default);

        Assert.Equal(SocialWriter.Slots(Week)[1].DueAt, post!.DueAt);
        Assert.Equal(idea.Id, (await _db.SocialPosts.SingleAsync(p => p.Id == post.Id)).IdeaId);
    }

    [Fact]
    public async Task Suggested_ideas_are_marked_as_from_ella()
    {
        await AddPost("Hot wall, cool room. #HeatArmor", false);
        var (writer, model) = Writer(JsonSerializer.Serialize(new { ideas = new[] { "Show the 18°F gap", "Explain reflectance", "Before and after", "Extra" } }));

        var ideas = await writer.SuggestIdeasAsync("u1", default);

        Assert.Contains("· Hot wall, cool room. · #HeatArmor", Assert.IsType<UserTurn>(model.Requests.Single().Turns.Single()).Text);
        Assert.Equal(3, ideas.Count);
        Assert.All(await _db.SocialIdeas.ToListAsync(), i => Assert.True(i.FromElla));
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
}

public class SocialFactsTests
{
    private const string Known = "Coated walls were 18°F cooler than bare walls in the July pilot.";

    [Theory]
    [InlineData("Heat Armor insulates your building from the Florida sun.", "insulates")]
    [InlineData("The app cannot see the insulation, the windows or the age of the AC.", "insulation")]
    [InlineData("Better than any R-value you've seen.", "R-value")]
    [InlineData("We offer guaranteed energy savings.", "guaranteed energy savings")]
    public void A_banned_word_is_flagged(string text, string word)
    {
        var check = SocialFacts.Check(text, Known);

        Assert.Contains(check, c => c.Kind == SocialFacts.Fix && c.Text.Contains($"\"{word}\""));
    }

    [Fact]
    public void A_number_not_in_the_library_is_flagged()
    {
        Assert.Contains(SocialFacts.Check("Walls ran 25°F cooler.", Known), c => c.Kind == SocialFacts.Fix && c.Text.Contains("25°F"));
    }

    [Fact]
    public void A_check_spot_is_a_fill_line()
    {
        Assert.Contains(SocialFacts.Check("Join us in [check: city] this week.", Known), c => c.Kind == SocialFacts.Fill);
    }

    [Fact]
    public void A_near_copy_of_a_recent_post_is_flagged()
    {
        var recent = new[] { (new DateTimeOffset(2026, 11, 24, 17, 0, 0, TimeSpan.Zero), "Coated walls were 18°F cooler in our July pilot. Want to see the data? #HeatArmor #Florida") };

        var check = SocialFacts.Check("Coated walls were 18°F cooler in our July pilot. Want the data? #HeatArmor #Florida", Known, recent);

        Assert.Contains(check, c => c.Kind == SocialFacts.Fix && c.Text == "Very similar to the post on Nov 24. Change it before approving.");
    }

    [Fact]
    public void A_different_post_is_not_flagged_as_similar()
    {
        var recent = new[] { (new DateTimeOffset(2026, 11, 24, 17, 0, 0, TimeSpan.Zero), "Coated walls were 18°F cooler in our July pilot. Want to see the data? #HeatArmor #Florida") };

        var check = SocialFacts.Check("Summer is coming. Ask Tim how a reflective roof keeps the top floor comfortable. #HeatArmor #Florida", Known, recent);

        Assert.DoesNotContain(check, c => c.Text.StartsWith("Very similar"));
    }

    [Fact]
    public void A_clean_post_is_ok()
    {
        var check = SocialFacts.Check("Coated walls were 18°F cooler in our July pilot. #HeatArmor", Known);

        Assert.Equal(SocialFacts.Ok, Assert.Single(check).Kind);
    }
}
