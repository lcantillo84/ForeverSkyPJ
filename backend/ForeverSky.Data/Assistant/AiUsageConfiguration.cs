using ForeverSky.Domain.Assistant;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForeverSky.Data.Assistant;

public class AiUsageConfiguration : IEntityTypeConfiguration<AiUsage>
{
    public void Configure(EntityTypeBuilder<AiUsage> b)
    {
        b.ToTable("ai_usage");
        b.HasKey(u => u.Id);
        b.Property(u => u.UserId).HasMaxLength(100);
        b.Property(u => u.Feature).HasMaxLength(50);
        b.Property(u => u.Model).HasMaxLength(50);
        b.Property(u => u.CostUsd).HasPrecision(12, 6);
        b.HasIndex(u => u.At);
        b.HasIndex(u => u.RunId);
    }
}
