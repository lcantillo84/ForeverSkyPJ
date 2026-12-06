using System.Text.RegularExpressions;
using ForeverSky.Api;
using ForeverSky.Api.Security;
using Microsoft.AspNetCore.Http;

namespace ForeverSky.Tests.Security;

public class WebPagesTests
{
    private static async Task<string> PolicyFor(string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        await new SecurityHeadersMiddleware(_ => Task.CompletedTask).InvokeAsync(context);
        return context.Response.Headers.ContentSecurityPolicy.ToString();
    }

    [Fact]
    public async Task Pages_may_load_their_own_scripts_and_fonts_but_the_api_allows_nothing()
    {
        Assert.Equal(SecurityHeadersMiddleware.ApiPolicy, await PolicyFor("/api/leads"));
        var page = await PolicyFor("/admin/projects");
        Assert.Contains("script-src 'self'", page);
        Assert.Contains("https://fonts.gstatic.com", page);
        Assert.Contains("frame-ancestors 'none'", page);
        Assert.DoesNotContain("unsafe-eval", page);
    }

    [Fact]
    public async Task The_picture_maker_preview_can_show_a_picture_made_in_the_browser()
    {
        var page = await PolicyFor("/admin/picture-maker");
        Assert.Contains("img-src 'self' data: blob:;", page);
        Assert.DoesNotContain("blob:", await PolicyFor("/api/social/posts/drafts"));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("admin/projects/abc", true)]
    [InlineData("apiary", true)]
    [InlineData("api", false)]
    [InlineData("api/leads/unknown", false)]
    public void Every_address_outside_the_api_gets_the_app_page(string path, bool page)
    {
        var pattern = Regex.Match(WebPages.Route, @"regex\((.*)\)\}$").Groups[1].Value;
        Assert.Equal(page, Regex.IsMatch(path, pattern));
    }

    [Fact]
    public void Built_files_are_cached_for_a_year_and_the_page_is_always_rechecked()
    {
        Assert.Contains("immutable", WebPages.CacheFor("/assets/index-abc.js"));
        Assert.Equal("no-cache", WebPages.CacheFor("/admin"));
    }

}
