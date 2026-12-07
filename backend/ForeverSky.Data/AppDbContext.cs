using ForeverSky.Domain.Assistant;
using ForeverSky.Domain.Audit;
using ForeverSky.Domain.Social;
using ForeverSky.Domain.Users;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ForeverSky.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<AiUsage> AiUsage => Set<AiUsage>();
    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();
    public DbSet<SocialIdea> SocialIdeas => Set<SocialIdea>();
    public DbSet<SocialPost> SocialPosts => Set<SocialPost>();
    public DbSet<SocialPostVersion> SocialPostVersions => Set<SocialPostVersion>();
    public DbSet<SocialPhoto> SocialPhotos => Set<SocialPhoto>();
    public DbSet<SocialLibraryPhoto> SocialLibraryPhotos => Set<SocialLibraryPhoto>();
    public DbSet<StudioFact> StudioFacts => Set<StudioFact>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<AppUser>(user =>
        {
            user.Property(u => u.DisplayName).HasMaxLength(100);
        });
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
