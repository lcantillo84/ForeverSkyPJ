using ForeverSky.Api.Social;

namespace ForeverSky.Tests.Social;

public class SocialCardsTests
{
    private static SocialPicture Card(string body, string? colour = null) => new(SocialCards.Design, "", SocialCards.Foot, "", "", body, colour);

    [Fact]
    public void Card_lines_come_from_the_post_without_hashtags_emoji_check_notes_or_asks()
    {
        const string honest = "Honest moment: I don't know yet if this will work. I'm trying anyway, and you get to watch 🤍\n\n#permanentjewelry #smallbusinessjourney #delraybeach #bocaraton";
        const string welder = "Meet my welder! Each chain is closed with a tiny spark, so no clasp is needed. Send me a message to book your piece. [check: what else you'd like to mention]";

        Assert.Equal(["Honest moment: I don't know yet if this will work.", "I'm trying anyway, and you get to watch"], SocialCards.Lines(honest));
        Assert.Equal(["Meet my welder!"], SocialCards.Lines(welder));
    }

    [Fact]
    public void A_line_that_repeats_or_holds_earlier_picture_words_is_skipped()
    {
        const string text = "Small steps still count ✦ One day at a time on my permanent jewelry journey.\n\n#permanentjewelry #momboss #delraybeach #bocaraton";

        var card = SocialCards.Card(text, [Card("Small steps\nstill count.")], []);

        Assert.Equal("One day at a time on my permanent jewelry journey.", card!.Body);
        Assert.True(SocialCards.Repeats("Sunday is a good day to slow down!", ["sunday is a good day to slow down."]));
        Assert.False(SocialCards.Repeats("Week one, done!", ["of many"]));
    }

    [Fact]
    public void No_card_when_every_line_was_already_used_so_words_never_repeat()
    {
        var card = SocialCards.Card("Some things are meant to be forever 🤍\n\n#permanentjewelry", [Card("Some things are meant to be forever.")], []);

        Assert.Null(card);
    }

    [Fact]
    public void Card_colour_avoids_colours_used_this_week_first_then_nearby()
    {
        Assert.Equal("cream", SocialCards.Colour([], []));
        Assert.Equal("blush", SocialCards.Colour([Card("a b c", "cream"), Card("d e f", "sage")], [Card("x y z", "cream"), Card("q r s", "sage")]));
        Assert.Equal("sage", SocialCards.Colour([Card("a b c", "cream")], []));
    }

    [Fact]
    public void Server_card_colours_match_the_picture_maker_colours()
    {
        var file = RepoFile(Path.Combine("frontend", "src", "lib", "postDesigns.ts"));
        var block = file[file.IndexOf("export const colours")..file.IndexOf("export const designs")];
        var names = System.Text.RegularExpressions.Regex.Matches(block, @"^\s+(\w+): \{ label", System.Text.RegularExpressions.RegexOptions.Multiline).Select(m => m.Groups[1].Value);

        Assert.Equal(SocialCards.Colours.Order(), names.Order());
        Assert.Contains(SocialCards.Design, SocialPicture.Designs);
    }

    private static string RepoFile(string relative)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, relative))) return File.ReadAllText(Path.Combine(dir.FullName, relative));
        throw new FileNotFoundException(relative);
    }
}
