namespace ForeverSky.Api;

public static class LiveAddress
{
    public const string RenderKey = "RENDER_EXTERNAL_URL";

    public static Dictionary<string, string?> Defaults(IConfiguration config)
    {
        var defaults = new Dictionary<string, string?>();
        var site = config[RenderKey]?.Trim().TrimEnd('/') ?? string.Empty;
        if (!site.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return defaults;
        if (string.IsNullOrWhiteSpace(config["Security:AllowedOrigins:0"])) defaults["Security:AllowedOrigins:0"] = site;
        if (string.IsNullOrWhiteSpace(config["Buffer:PublicBaseUrl"])) defaults["Buffer:PublicBaseUrl"] = site;
        return defaults;
    }
}
