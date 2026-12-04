using ForeverSky.Domain.Social;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForeverSky.Data.Social;

public class StudioFactConfiguration : IEntityTypeConfiguration<StudioFact>
{
    public static readonly DateTimeOffset SeededAt = new(2026, 12, 4, 0, 0, 0, TimeSpan.Zero);

    public static readonly StudioFact[] Seed =
    [
        Fact("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a01", StudioFactCategory.Studio, "About Forever Sky",
            "Forever Sky is a permanent jewelry studio in Delray Beach, Florida. Pieces: bracelet, anklet, necklace, ring and hand chain, cut to fit and welded closed."),
        Fact("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a02", StudioFactCategory.Studio, "Social accounts",
            "Instagram @foreversky_pj: 14 followers and 1 post so far. Facebook Page: Forever Sky Permanent Jewelry. TikTok is connected too."),
        Fact("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a03", StudioFactCategory.Metals, "Metals",
            "Two metal tiers: Silver and Gold-filled."),
        Fact("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a04", StudioFactCategory.Prices, "Silver tier prices",
            "Silver: Bracelet $75, Anklet $95, Ring $50, Necklace $130, Hand chain $140."),
        Fact("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a05", StudioFactCategory.Prices, "Gold-filled tier prices",
            "Gold-filled: Bracelet $85, Anklet $125, Ring $60, Necklace $140, Hand chain $150."),
        Fact("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a06", StudioFactCategory.Chains, "Standard lengths",
            "Standard lengths: Bracelet 7 in, Anklet 10 in, Necklace 16 in, Hand chain 8.5 in, Ring 2.5 in. Every piece is cut to fit."),
        Fact("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a07", StudioFactCategory.Chains, "Alissa",
            "Alissa is a Silver tier chain."),
        Fact("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a08", StudioFactCategory.Aftercare, "Everyday care",
            "Rinse with water. Clean often with a soft toothbrush and a little dish soap, then pat dry. Keep harsh chemicals away, and limit long pool time, lotion and perfume on the chain."),
        Fact("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a09", StudioFactCategory.Aftercare, "Taking it off",
            "To take a piece off, cut the small jump ring with household scissors or a nail clipper."),
        Fact("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a10", StudioFactCategory.Examples, "Topic: is permanent jewelry safe?",
            "A carousel that answers a common worry in plain words: how the weld works, that it takes about a minute, and that a trained artist uses a quality welder and quality chain. Topic and style only; never promise it is safe for everyone."),
        Fact("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a11", StudioFactCategory.Examples, "Topic: why book permanent jewelry for your party",
            "A carousel for hosts: guests pick a chain and get it welded on in real time, so the night feels personal and memorable. Short, warm lines, one idea per slide, ends with an invitation to book."),
    ];

    public void Configure(EntityTypeBuilder<StudioFact> builder)
    {
        builder.ToTable("studio_facts");
        builder.Property(f => f.Category).HasConversion<string>().HasMaxLength(20);
        builder.Property(f => f.Title).HasMaxLength(200);
        builder.Property(f => f.Text).HasMaxLength(4000);
        builder.HasData(Seed);
    }

    private static StudioFact Fact(string id, StudioFactCategory category, string title, string text) =>
        new() { Id = Guid.Parse(id), Category = category, Title = title, Text = text, UpdatedAt = SeededAt };
}
