using System.Text.Json;
using ForeverSky.Api.Assistant;
using ForeverSky.Api.Security;
using ForeverSky.Api.Users;
using ForeverSky.Data;
using ForeverSky.Domain.Assistant;
using ForeverSky.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ForeverSky.Tests.Assistant;

public class AssistantServiceTests
{
    private class FakeModel(params ChatReply[] replies) : IChatModel
    {
        private readonly Queue<ChatReply> _replies = new(replies);
        public List<ChatRequest> Requests { get; } = [];

        public Task<ChatReply> SendAsync(ChatRequest request, CancellationToken ct)
        {
            Requests.Add(request);
            return Task.FromResult(_replies.Count > 1 ? _replies.Dequeue() : _replies.Peek());
        }
    }

    private static readonly IReadOnlyList<string> Viewer = Permissions.ForRoles([Roles.Viewer]);
    private static readonly IReadOnlyList<string> Owner = Permissions.ForRoles([Roles.Owner]);

    private static ChatToolCall Call(string name, object? input = null) => new(Guid.NewGuid().ToString(), name, JsonSerializer.SerializeToElement(input ?? new { }));

    private static ChatReply Tools(params ChatToolCall[] calls) => new(string.Empty, calls, 1000, 100, false);

    private static ChatReply Answer(string text) => new(text, [], 1000, 100, false);

    private static (AssistantService Service, AppDbContext Db) Create(FakeModel model, Action<LlmOptions>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection();
        services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddIdentityCore<AppUser>(SecurityExtensions.ConfigureIdentity).AddRoles<IdentityRole>().AddEntityFrameworkStores<AppDbContext>().AddDefaultTokenProviders();
        services.AddSingleton(Options.Create(new SecurityOptions { AllowedOrigins = ["https://foreversky.com"] }));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<UserAdminService>();
        var sp = services.BuildServiceProvider();
        var users = sp.GetRequiredService<UserManager<AppUser>>();
        users.CreateAsync(new AppUser { UserName = "titan@x.com", Email = "titan@x.com", DisplayName = "Titan" }).GetAwaiter().GetResult();
        var db = sp.GetRequiredService<AppDbContext>();
        var options = new LlmOptions { ApiKey = "test-key", MaxRounds = 3, MaxLookups = 2 };
        configure?.Invoke(options);
        return (new AssistantService(model, Options.Create(options), db, sp, TimeProvider.System), db);
    }

    [Fact]
    public void Only_owners_get_user_tools()
    {
        Assert.DoesNotContain(AssistantTools.For(Viewer), t => t.Spec.Name == "list_users");
        Assert.Contains(AssistantTools.For(Owner), t => t.Spec.Name == "list_users");
        Assert.All(AssistantTools.Data, t => Assert.Contains(t.Permission, Permissions.All));
    }

    [Fact]
    public async Task Looks_up_data_then_answers_and_logs_the_cost()
    {
        var model = new FakeModel(Tools(Call("list_users")), Answer("Titan is invited."));
        var (service, db) = Create(model);

        var result = await service.AskAsync("u1", Owner, "Who can sign in?", [], false, CancellationToken.None);

        Assert.Equal("Titan is invited.", result.Answer);
        Assert.Equal("list_users", Assert.Single(result.Steps).Tool);
        Assert.Equal("claude-sonnet-5-5", result.Model);
        Assert.Equal(2, await db.AiUsage.CountAsync());
        Assert.Equal(0.006m, result.CostUsd);
        var toolResult = Assert.IsType<ToolResultsTurn>(model.Requests[1].Turns[^1]).Results[0];
        Assert.Contains("Table r1", toolResult.Content);
        Assert.Contains("titan@x.com", toolResult.Content);
    }

    [Fact]
    public async Task Follow_up_lines_become_buttons_and_leave_the_answer()
    {
        var model = new FakeModel(Tools(Call("list_users")), Answer("Titan is invited.\n\nFollow-up: Chart the daily peaks?\n- Follow-up: Which hour was hottest?"));
        var (service, _) = Create(model);

        var result = await service.AskAsync("u1", Owner, "Who can sign in?", [], false, CancellationToken.None);

        Assert.Equal("Titan is invited.", result.Answer);
        Assert.Equal(["Chart the daily peaks?", "Which hour was hottest?"], result.FollowUps);
    }

    [Fact]
    public async Task Think_harder_uses_the_smart_model()
    {
        var model = new FakeModel(Answer("ok"));
        var (service, _) = Create(model);

        var result = await service.AskAsync("u1", Viewer, "q", [], true, CancellationToken.None);

        Assert.Equal("claude-opus-5-5", result.Model);
        Assert.True(model.Requests[0].Deep);
    }

    [Fact]
    public async Task A_tool_the_user_lacks_is_refused_and_never_runs()
    {
        var model = new FakeModel(Tools(Call("list_users")), Answer("I can't see users."));
        var (service, _) = Create(model);

        var result = await service.AskAsync("u1", Viewer, "Who are the users?", [], false, CancellationToken.None);

        var denied = Assert.IsType<ToolResultsTurn>(model.Requests[1].Turns[^1]).Results[0];
        Assert.True(denied.IsError);
        Assert.Contains("Not available", denied.Content);
        Assert.Empty(result.Steps);
        Assert.DoesNotContain(model.Requests[0].Tools, t => t.Name == "list_users");
    }

    [Fact]
    public async Task Lookups_and_rounds_are_capped()
    {
        var model = new FakeModel(Tools(Call("list_users"), Call("list_users"), Call("list_users")));
        var (service, _) = Create(model);

        var result = await service.AskAsync("u1", Owner, "loop", [], false, CancellationToken.None);

        Assert.Equal(2, result.Steps.Count);
        Assert.Equal(4, model.Requests.Count);
        Assert.Contains(model.Requests[^1].Turns, t => t is UserTurn u && u.Text.Contains("out of lookups"));
    }

    [Fact]
    public async Task Charts_come_only_from_real_tables()
    {
        var model = new FakeModel(
            Tools(Call("list_users")),
            Tools(Call("render_chart", new { table = "made-up", x = "a", y = new[] { "b" } })),
            Answer("Here are the users.\nFollow-up: Which day was hottest?"));
        var (service, _) = Create(model);

        var result = await service.AskAsync("u1", Owner, "Chart the users", [], false, CancellationToken.None);

        Assert.Empty(result.Charts);
        Assert.Equal(["Which day was hottest?"], result.FollowUps);
    }

    [Fact]
    public async Task Budget_cap_and_missing_key_stop_before_any_ai_call()
    {
        var model = new FakeModel(Answer("x"));
        var (noKey, _) = Create(model, o => o.ApiKey = "");
        await Assert.ThrowsAsync<AssistantUnavailableException>(() => noKey.AskAsync("u", Viewer, "q", [], false, CancellationToken.None));

        var (capped, db) = Create(model, o => o.MonthlyCapUsd = 1m);
        db.AiUsage.Add(new AiUsage { At = DateTimeOffset.UtcNow, CostUsd = 1m, Model = "m", UserId = "u", Feature = "assistant" });
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<AssistantUnavailableException>(() => capped.AskAsync("u", Viewer, "q", [], false, CancellationToken.None));

        Assert.Empty(model.Requests);
    }

    [Fact]
    public async Task Note_draft_keeps_only_the_short_note_and_bills_the_light_model()
    {
        var model = new FakeModel(Answer("**Titan pilot proof**\n- CoolCrete wall ran 8.9°F cooler on average (Titan pilot data).\n- Lower on 25 of 25 days."));
        var (service, db) = Create(model);

        var note = await service.NoteDraftAsync("owner-1", "How did Titan go?", "Hi! Great question. The Titan pilot showed...", CancellationToken.None);

        Assert.Equal("Titan pilot proof", note!.Title);
        Assert.Equal("- CoolCrete wall ran 8.9°F cooler on average (Titan pilot data).\n- Lower on 25 of 25 days.", note.Text);
        var request = Assert.Single(model.Requests);
        Assert.Equal((new LlmOptions().Light, false, false), (request.Model, request.Think, request.Cache));
        Assert.Empty(request.Tools);
        Assert.Equal("save-note", Assert.Single(db.AiUsage).Feature);
    }

    [Theory]
    [InlineData("NOTHING")]
    [InlineData("Only a title")]
    public void Note_with_nothing_worth_keeping_is_not_saved(string reply) => Assert.Null(AssistantService.ParseNote(reply));

    [Fact]
    public void Note_is_cut_to_the_size_limits()
    {
        var note = AssistantService.ParseNote("Title: " + new string('t', 200) + "\n- " + new string('x', 3000))!;

        Assert.Equal(AssistantService.NoteTitleChars, note.Title.Length);
        Assert.Equal(AssistantService.NoteChars, note.Text.Length);
    }

    [Fact]
    public async Task Note_draft_respects_the_monthly_budget()
    {
        var model = new FakeModel(Answer("x"));
        var (service, _) = Create(model, o => o.MonthlyCapUsd = 0);

        await Assert.ThrowsAsync<AssistantUnavailableException>(() => service.NoteDraftAsync("owner-1", "q", "a", CancellationToken.None));
        Assert.Empty(model.Requests);
    }

    [Fact]
    public void Sky_works_for_forever_sky_and_never_mentions_the_old_business() =>
        Assert.True(AssistantService.Prompt.Contains("You are Sky") && AssistantService.Prompt.Contains("Forever Sky")
            && !AssistantService.Prompt.Contains("Heat Armor") && !AssistantService.Prompt.Contains("Ella") && !AssistantService.Prompt.Contains("Tim"));
}
