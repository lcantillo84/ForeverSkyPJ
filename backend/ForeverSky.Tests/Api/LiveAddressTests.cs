using ForeverSky.Api;
using Microsoft.Extensions.Configuration;

namespace ForeverSky.Tests.Api;

public class LiveAddressTests
{
    private static IConfiguration Config(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value))).Build();

    [Fact]
    public void Render_address_becomes_the_allowed_origin_and_the_photo_address_for_buffer()
    {
        var defaults = LiveAddress.Defaults(Config((LiveAddress.RenderKey, "https://foreversky.onrender.com/")));

        Assert.Equal("https://foreversky.onrender.com", defaults["Security:AllowedOrigins:0"]);
        Assert.Equal("https://foreversky.onrender.com", defaults["Buffer:PublicBaseUrl"]);
    }

    [Fact]
    public void Addresses_set_by_hand_win_so_a_domain_can_be_added_later()
    {
        var defaults = LiveAddress.Defaults(Config((LiveAddress.RenderKey, "https://foreversky.onrender.com"),
            ("Security:AllowedOrigins:0", "https://foreversky.com"), ("Buffer:PublicBaseUrl", "https://foreversky.com")));

        Assert.Empty(defaults);
    }

    [Theory]
    [InlineData("")]
    [InlineData("http://foreversky.onrender.com")]
    public void Nothing_changes_on_a_laptop_or_without_https(string site)
    {
        Assert.Empty(LiveAddress.Defaults(Config((LiveAddress.RenderKey, site))));
        Assert.Empty(LiveAddress.Defaults(Config()));
    }

    [Fact]
    public void The_app_reads_the_render_address_at_startup()
    {
        var builder = new ConfigurationBuilder().AddInMemoryCollection([new(LiveAddress.RenderKey, "https://foreversky.onrender.com"), new("Security:AllowedOrigins:0", "")]);
        var first = builder.Build();
        var config = builder.AddInMemoryCollection(LiveAddress.Defaults(first)).Build();

        Assert.Equal("https://foreversky.onrender.com", config["Security:AllowedOrigins:0"]);
        Assert.Equal("https://foreversky.onrender.com", config["Buffer:PublicBaseUrl"]);
    }
}
