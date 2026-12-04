using ForeverSky.Api.Audit;
using ForeverSky.Api.Social;
using ForeverSky.Data;
using ForeverSky.Data.Social;
using ForeverSky.Domain.Social;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ForeverSky.Tests.Social;

public class StudioFactsTests
{
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private StudioFacts Facts() => new(_db, TimeProvider.System);

    private StudioFactsController Controller() =>
        new(Facts(), new AuditLog(_db, new HttpContextAccessor(), TimeProvider.System))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

    private async Task Seed()
    {
        _db.StudioFacts.AddRange(StudioFactConfiguration.Seed.Select(f => new StudioFact { Id = f.Id, Category = f.Category, Title = f.Title, Text = f.Text, UpdatedAt = f.UpdatedAt }));
        await _db.SaveChangesAsync();
    }

    [Fact]
    public void Seeded_prices_match_the_sunstone_tiers_exactly()
    {
        var prices = StudioFactConfiguration.Seed.Where(f => f.Category == StudioFactCategory.Prices).ToDictionary(f => f.Title, f => f.Text);

        Assert.Equal("Silver: Bracelet $75, Anklet $95, Ring $50, Necklace $130, Hand chain $140.", prices["Silver tier prices"]);
        Assert.Equal("Gold-filled: Bracelet $85, Anklet $125, Ring $60, Necklace $140, Hand chain $150.", prices["Gold-filled tier prices"]);
    }

    [Fact]
    public void Seeded_facts_pass_their_own_jewelry_check()
    {
        var known = string.Join("\n", StudioFactConfiguration.Seed.Select(f => $"{f.Title}\n{f.Text}"));

        Assert.All(StudioFactConfiguration.Seed.Where(f => f.Category != StudioFactCategory.Examples),
            f => Assert.Equal(SocialFacts.Ok, Assert.Single(SocialFacts.Check(f.Text, known)).Kind));
    }

    [Fact]
    public void Nothing_seeded_promises_free_repairs_re_welds_or_a_party_minimum()
    {
        var all = string.Join("\n", StudioFactConfiguration.Seed.Select(f => f.Text)).ToLowerInvariant();

        Assert.DoesNotContain("repair", all);
        Assert.DoesNotContain("re-weld", all);
        Assert.DoesNotContain("$500", all);
    }

    [Fact]
    public async Task Search_gives_facts_without_examples_and_examples_come_on_their_own()
    {
        await Seed();

        var hits = await Facts().SearchAsync("anything", default);
        var examples = await Facts().ExamplesAsync(default);

        Assert.Contains(hits, h => h.Source == "Prices · Silver tier prices" && h.Text.Contains("$75"));
        Assert.DoesNotContain(hits, h => h.Source.StartsWith("Post examples"));
        Assert.Equal(2, examples.Count);
        Assert.All(examples, e => Assert.StartsWith("Topic:", e.Source));
    }

    [Fact]
    public async Task Owner_adds_changes_and_deletes_a_fact_and_each_is_audited()
    {
        var added = Assert.IsType<StudioFactResponse>(Assert.IsType<OkObjectResult>(
            await Controller().Add(new StudioFactRequest("Events", "Delray Green Market", "Saturday Dec 12, 9 to 1, booth by the fountain."), default)).Value);

        Assert.IsType<OkObjectResult>(await Controller().Update(added.Id, new StudioFactRequest("Events", "Delray Green Market", "Saturday Dec 12, 9 to 2."), default));
        Assert.Equal("Saturday Dec 12, 9 to 2.", (await _db.StudioFacts.SingleAsync()).Text);

        Assert.IsType<NoContentResult>(await Controller().Delete(added.Id, default));
        Assert.Empty(_db.StudioFacts);
        Assert.Equal(3, await _db.AuditLog.CountAsync());
    }

    [Fact]
    public async Task Unknown_fact_is_not_found()
    {
        Assert.IsType<NotFoundResult>(await Controller().Update(Guid.NewGuid(), new StudioFactRequest("Events", "x", "y"), default));
        Assert.IsType<NotFoundResult>(await Controller().Delete(Guid.NewGuid(), default));
    }

    [Fact]
    public async Task Adding_past_the_limit_is_refused()
    {
        _db.StudioFacts.AddRange(Enumerable.Range(0, StudioFacts.Max).Select(i => new StudioFact { Id = Guid.NewGuid(), Title = $"Fact {i}", Text = "x" }));
        await _db.SaveChangesAsync();

        Assert.IsType<BadRequestObjectResult>(await Controller().Add(new StudioFactRequest("Chains", "One more", "x"), default));
    }

    [Theory]
    [InlineData("Events", "Market", "Saturday", true)]
    [InlineData("GiftCards", "Gift cards", "Any amount", true)]
    [InlineData("Examples", "Topic", "Style", true)]
    [InlineData("Pilots", "Market", "Saturday", false)]
    [InlineData("events", "Market", "Saturday", false)]
    [InlineData("3", "Market", "Saturday", false)]
    [InlineData("Events", "", "Saturday", false)]
    [InlineData("Events", "Market", "", false)]
    public void Request_needs_a_known_category_a_title_and_text(string category, string title, string text, bool valid) =>
        Assert.Equal(valid, new StudioFactRequestValidator().Validate(new StudioFactRequest(category, title, text)).IsValid);
}
