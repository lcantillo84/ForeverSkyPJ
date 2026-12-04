using ForeverSky.Domain.Social;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForeverSky.Data.Social;

public class StudioFactConfiguration : IEntityTypeConfiguration<StudioFact>
{
    public void Configure(EntityTypeBuilder<StudioFact> builder)
    {
        builder.ToTable("studio_facts");
        builder.Property(f => f.Title).HasMaxLength(200);
        builder.Property(f => f.Text).HasMaxLength(4000);
    }
}
