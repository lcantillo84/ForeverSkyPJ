using System.Net;
using System.Text;
using System.Text.Json;
using ForeverSky.Api.Social;
using Microsoft.Extensions.Options;
using Buffer = ForeverSky.Api.Social.Buffer;

namespace ForeverSky.Tests.Social;

public class BufferTests
{
    private readonly FakeBuffer _api = new();
    private static readonly BufferChannel TikTok = new("ch-tt", "foreversky", "Forever Sky", "tiktok", "", false, false);
    private static readonly BufferChannel Instagram = new("ch-ig", "foreversky", "Forever Sky", "instagram", "", false, false);
    private static readonly BufferChannel Facebook = new("ch-fb", "foreversky", "Forever Sky", "facebook", "", false, false);

    private const string Site = "https://foreversky.test";

    public BufferTests() => Buffer.RetryDelays = [TimeSpan.Zero, TimeSpan.Zero];

    private Buffer NewBuffer(string key = "") => new(new HttpClient(_api), Options.Create(new BufferOptions { ApiKey = key.Length > 0 ? key : $"key-{Guid.NewGuid()}", PublicBaseUrl = Site }));

    [Fact]
    public async Task Create_sends_a_bearer_key_custom_schedule_utc_time_and_no_assets_without_a_photo()
    {
        _api.Reply = """{"data":{"createPost":{"post":{"id":"p1","status":"scheduled","dueAt":"2026-12-02T14:00:00Z"}}}}""";
        var due = new DateTimeOffset(2026, 12, 2, 9, 0, 0, TimeSpan.FromHours(-5));

        var post = await NewBuffer("secret-key").CreateAsync(Facebook, "New chains \"today\"\nline two ☀️", due, null, default);

        var call = _api.Calls.Single();
        Assert.Equal("https://api.buffer.com/", call.Url);
        Assert.Equal("Bearer secret-key", call.Auth);
        Assert.Contains("mode: customScheduled", call.Query);
        Assert.Contains("schedulingType: automatic", call.Query);
        Assert.Contains("dueAt: \"2026-12-02T14:00:00Z\"", call.Query);
        Assert.Contains("channelId: \"ch-fb\"", call.Query);
        Assert.Contains("assets: []", call.Query);
        Assert.Contains("text: \"New chains \\\"today\\\"\\nline two ☀️\"", call.Query);
        Assert.Equal("p1", post.Id);
    }

    [Fact]
    public async Task Waiting_counts_scheduled_posts_per_channel_including_ones_added_by_hand()
    {
        _api.Reply = """{"data":{"posts":{"edges":[{"node":{"id":"a","channelId":"ch-fb"}},{"node":{"id":"b","channelId":"ch-fb"}},{"node":{"id":"c","channelId":"ch-ig"}}]}}}""";

        var waiting = await NewBuffer().WaitingAsync(default);

        Assert.Equal(new Dictionary<string, int> { ["ch-fb"] = 2, ["ch-ig"] = 1 }, waiting);
        Assert.Contains("filter: { status: [scheduled] }", _api.Calls.Last().Query);
    }

    [Fact]
    public async Task Instagram_sends_the_photo_and_feed_metadata()
    {
        _api.Reply = """{"data":{"createPost":{"post":{"id":"p2","status":"scheduled","dueAt":"2026-12-02T14:00:00Z"}}}}""";

        await NewBuffer().CreateAsync(Instagram, "Hi", DateTimeOffset.UtcNow, "https://foreversky.test/api/social/photos/abc", default);

        var query = _api.Calls.Single().Query;
        Assert.Contains("assets: [{ image: { url: \"https://foreversky.test/api/social/photos/abc\" } }]", query);
        Assert.Contains("metadata: { instagram: { type: post, shouldShareToFeed: true } }", query);
    }

    [Fact]
    public async Task Facebook_sends_post_metadata()
    {
        _api.Reply = """{"data":{"createPost":{"post":{"id":"p3","status":"scheduled","dueAt":null}}}}""";

        await NewBuffer().CreateAsync(Facebook, "Hi", DateTimeOffset.UtcNow, null, default);

        Assert.Contains("metadata: { facebook: { type: post } }", _api.Calls.Single().Query);
    }

    [Theory]
    [InlineData("instagram", "Instagram needs a photo.")]
    [InlineData("tiktok", "TikTok needs a photo.")]
    public async Task Instagram_and_tiktok_without_a_photo_are_refused_before_calling_Buffer(string service, string message)
    {
        var channel = service == "tiktok" ? TikTok : Instagram;

        var ex = await Assert.ThrowsAsync<BufferException>(() => NewBuffer().CreateAsync(channel, "Hi", DateTimeOffset.UtcNow, null, default));

        Assert.Equal(message, ex.Message);
        Assert.Empty(_api.Calls);
    }

    [Fact]
    public async Task A_mutation_error_becomes_a_buffer_exception()
    {
        _api.Reply = """{"data":{"createPost":{"message":"Channel is disconnected"}}}""";

        var ex = await Assert.ThrowsAsync<BufferException>(() => NewBuffer().CreateAsync(Facebook, "Hi", DateTimeOffset.UtcNow, null, default));

        Assert.Equal("Channel is disconnected", ex.Message);
    }

    [Theory]
    [InlineData("UNAUTHORIZED", "API key")]
    [InlineData("RATE_LIMIT_EXCEEDED", "daily limit")]
    [InlineData("SOMETHING_ELSE", "Bad input")]
    public async Task Top_level_errors_become_a_buffer_exception(string code, string expected)
    {
        _api.Reply = $$$"""{"errors":[{"message":"Bad input","extensions":{"code":"{{{code}}}"}}],"data":null}""";

        var ex = await Assert.ThrowsAsync<BufferException>(() => NewBuffer().DeleteAsync("p1", default));

        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public async Task Delete_sends_the_id_and_reads_a_mutation_error()
    {
        _api.Reply = """{"data":{"deletePost":{"message":"Post already sent"}}}""";

        var ex = await Assert.ThrowsAsync<BufferException>(() => NewBuffer().DeleteAsync("p9", default));

        Assert.Contains("deletePost(input: { id: \"p9\" })", _api.Calls.Single().Query);
        Assert.Equal("Post already sent", ex.Message);
    }

    [Fact]
    public async Task Channels_look_up_the_organization_once_and_read_each_channel()
    {
        var buffer = NewBuffer();

        var first = await buffer.ChannelsAsync(default);
        await buffer.ChannelsAsync(default);

        Assert.Equal(3, _api.Calls.Count);
        Assert.Single(_api.Calls, c => c.Query.Contains("organizations"));
        Assert.Contains("organizationId: \"org-1\"", _api.Calls[1].Query);
        var ig = Assert.Single(first, c => c.Service == "instagram");
        Assert.Equal(("ch-ig", "foreversky", true, false), (ig.Id, ig.Name, ig.Disconnected, ig.Paused));
    }

    [Fact]
    public async Task Status_returns_the_live_link_and_any_error()
    {
        _api.Reply = """{"data":{"post":{"id":"p1","status":"error","sentAt":null,"externalLink":null,"error":{"message":"Image too small"}}}}""";

        var status = await NewBuffer().StatusAsync("p1", default);

        Assert.Equal(("error", null, "Image too small"), (status.Status, status.Link, status.Error));
    }

    [Fact]
    public async Task Nothing_is_called_without_a_key()
    {
        var buffer = new Buffer(new HttpClient(_api), Options.Create(new BufferOptions()));

        Assert.False(buffer.Configured);
        await Assert.ThrowsAsync<BufferException>(() => buffer.StatusAsync("p1", default));
        Assert.Empty(_api.Calls);
    }

    [Fact]
    public void Photo_urls_use_the_public_site()
    {
        var id = Guid.NewGuid();

        Assert.Equal($"https://foreversky.test/api/social/photos/{id}", NewBuffer().PhotoUrl(id));
        var noSite = new Buffer(new HttpClient(_api), Options.Create(new BufferOptions { ApiKey = "k" }));
        Assert.StartsWith("Photo posts work once the site is live", Assert.Throws<BufferException>(() => noSite.PhotoUrl(id)).Message);
    }

    private sealed class FakeBuffer : HttpMessageHandler
    {
        public record Call(string Url, string Auth, string Query);
        public List<Call> Calls { get; } = [];
        public string? Reply { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var query = body.RootElement.GetProperty("query").GetString()!;
            Calls.Add(new(request.RequestUri!.ToString(), request.Headers.Authorization!.ToString(), query));
            var json = (query.Contains("organizations") ? null : Reply) ?? (query.Contains("organizations")
                ? """{"data":{"account":{"organizations":[{"id":"org-1","name":"Forever Sky"}]}}}"""
                : """{"data":{"channels":[{"id":"ch-tt","name":"foreversky","displayName":"Forever Sky","service":"tiktok","avatar":"","isDisconnected":false,"isQueuePaused":false},{"id":"ch-ig","name":"foreversky","displayName":"Forever Sky","service":"instagram","avatar":"","isDisconnected":true,"isQueuePaused":false}]}}""");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }
}
