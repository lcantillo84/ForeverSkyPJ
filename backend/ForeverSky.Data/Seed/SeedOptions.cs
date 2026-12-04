namespace ForeverSky.Data.Seed;

public class SeedOptions
{
    public const string SectionName = "Seed";

    public bool TestUsers { get; set; }
    public string TestUserPassword { get; set; } = string.Empty;
    public string? OwnerEmail { get; set; }
}
