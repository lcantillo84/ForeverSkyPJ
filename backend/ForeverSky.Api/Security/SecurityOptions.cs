namespace ForeverSky.Api.Security;

public class SecurityOptions
{
    public const string SectionName = "Security";

    public string[] AllowedOrigins { get; set; } = [];
}
