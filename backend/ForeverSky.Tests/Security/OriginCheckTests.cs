using ForeverSky.Api.Security;
using Microsoft.AspNetCore.Http;

namespace ForeverSky.Tests.Security;

public class OriginCheckTests
{
    private static readonly string[] Allowed = ["https://foreversky.com"];

    private static HttpRequest Request(string method, string? origin = null, string? referer = null, string path = "/api/x")
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("api.foreversky.com");
        context.Request.Path = path;
        if (origin is not null) context.Request.Headers.Origin = origin;
        if (referer is not null) context.Request.Headers.Referer = referer;
        return context.Request;
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    public void Safe_methods_pass_without_origin(string method) =>
        Assert.True(OriginCheckMiddleware.IsAllowed(Request(method), Allowed));

    [Fact]
    public void Write_from_allowed_origin_passes() =>
        Assert.True(OriginCheckMiddleware.IsAllowed(Request("POST", "https://foreversky.com"), Allowed));

    [Fact]
    public void Write_from_other_origin_is_blocked() =>
        Assert.False(OriginCheckMiddleware.IsAllowed(Request("POST", "https://evil.example"), Allowed));

    [Fact]
    public void Write_without_origin_or_referer_is_blocked() =>
        Assert.False(OriginCheckMiddleware.IsAllowed(Request("DELETE"), Allowed));

    [Fact]
    public void Write_with_allowed_referer_passes() =>
        Assert.True(OriginCheckMiddleware.IsAllowed(Request("POST", referer: "https://foreversky.com/admin/users"), Allowed));

    [Fact]
    public void Stripe_webhook_is_exempt() =>
        Assert.True(OriginCheckMiddleware.IsAllowed(Request("POST", path: "/api/store/stripe-webhook"), Allowed));
}
