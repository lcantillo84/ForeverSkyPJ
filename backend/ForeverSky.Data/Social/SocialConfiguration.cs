using ForeverSky.Domain.Social;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForeverSky.Data.Social;

public class SocialIdeaConfiguration : IEntityTypeConfiguration<SocialIdea>
{
    public void Configure(EntityTypeBuilder<SocialIdea> b)
    {
        b.ToTable("social_ideas");
        b.HasKey(i => i.Id);
        b.Property(i => i.Text).HasMaxLength(500);
    }
}

public class SocialPostConfiguration : IEntityTypeConfiguration<SocialPost>
{
    public void Configure(EntityTypeBuilder<SocialPost> b)
    {
        b.ToTable("social_posts");
        b.HasKey(p => p.Id);
        b.HasIndex(p => p.DueAt);
        b.Property(p => p.Channels).HasMaxLength(100);
        b.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(p => p.PhotoIdea).HasMaxLength(300);
        b.Property(p => p.RejectReason).HasMaxLength(200);
        b.Property(p => p.BufferIds).HasMaxLength(400);
        b.Property(p => p.Links).HasMaxLength(1000);
        b.Property(p => p.Error).HasMaxLength(500);
        b.Property(p => p.Story).HasMaxLength(120);
        b.Property(p => p.Beat).HasMaxLength(80);
        b.Property(p => p.Picture).HasMaxLength(1500);
        b.HasOne<SocialIdea>().WithMany().HasForeignKey(p => p.IdeaId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne<SocialPhoto>().WithMany().HasForeignKey(p => p.PhotoId).OnDelete(DeleteBehavior.SetNull);
        b.HasMany(p => p.Versions).WithOne().HasForeignKey(v => v.PostId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class SocialPostVersionConfiguration : IEntityTypeConfiguration<SocialPostVersion>
{
    public void Configure(EntityTypeBuilder<SocialPostVersion> b)
    {
        b.ToTable("social_post_versions");
        b.HasKey(v => v.Id);
        b.HasIndex(v => new { v.PostId, v.Number }).IsUnique();
        b.Property(v => v.Text).HasMaxLength(2200);
        b.Property(v => v.Instruction).HasMaxLength(300);
    }
}

public class SocialPhotoConfiguration : IEntityTypeConfiguration<SocialPhoto>
{
    public void Configure(EntityTypeBuilder<SocialPhoto> b)
    {
        b.ToTable("social_photos");
        b.HasKey(p => p.Id);
        b.Property(p => p.ContentType).HasMaxLength(50);
        b.Property(p => p.Consent).HasConversion<string>().HasMaxLength(20);
    }
}

public class SocialLibraryPhotoConfiguration : IEntityTypeConfiguration<SocialLibraryPhoto>
{
    public void Configure(EntityTypeBuilder<SocialLibraryPhoto> b)
    {
        b.ToTable("social_library_photos");
        b.HasKey(p => p.Id);
        b.HasIndex(p => p.CreatedAt);
        b.Property(p => p.ContentType).HasMaxLength(50);
        b.Property(p => p.Consent).HasConversion<string>().HasMaxLength(20);
        b.Property(p => p.Note).HasMaxLength(80);
    }
}
