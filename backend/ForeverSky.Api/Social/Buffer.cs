using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace ForeverSky.Api.Social;

public class BufferOptions
{
    public const string SectionName = "Buffer";
    public string ApiKey { get; set; } = string.Empty;
    public string PublicBaseUrl { get; set; } = string.Empty;
}

public class BufferException(string message) : Exception(message);

public record BufferChannel(string Id, string Name, string DisplayName, string Service, string Avatar, bool Disconnected, bool Paused);
public record BufferPost(string Id, string Status, DateTimeOffset? DueAt);
public record BufferMetrics(string Id, IReadOnlyDictionary<string, double> Values);
public record BufferPostStatus(string Id, string Status, DateTimeOffset? SentAt, string? Link, string? Error);

public class Buffer(HttpClient http, IOptions<BufferOptions> options)
{
    public const string ApiUrl = "https://api.buffer.com";
    public static TimeSpan[] RetryDelays { get; set; } = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(8)];
    private static readonly ConcurrentDictionary<string, string> Organizations = new();
    private static readonly JsonSerializerOptions Literal = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private readonly BufferOptions _o = options.Value;

    public bool Configured => _o.ApiKey.Length > 0;

    public string PhotoUrl(Guid photoId) => _o.PublicBaseUrl.Length == 0
        ? throw new BufferException("Photo posts work once the site is live: Buffer needs a public web address to fetch the photo.")
        : $"{_o.PublicBaseUrl.TrimEnd('/')}/api/social/photos/{photoId}";

    public async Task<IReadOnlyList<BufferChannel>> ChannelsAsync(CancellationToken ct)
    {
        var org = await OrganizationAsync(ct);
        using var doc = await SendAsync($"query {{ channels(input: {{ organizationId: {Str(org)} }}) {{ id name displayName service avatar isDisconnected isQueuePaused }} }}", true, ct);
        return doc.RootElement.GetProperty("data").GetProperty("channels").EnumerateArray()
            .Select(c => new BufferChannel(Text(c, "id"), Text(c, "name"), Text(c, "displayName"), Text(c, "service").ToLowerInvariant(), Text(c, "avatar"), Flag(c, "isDisconnected"), Flag(c, "isQueuePaused")))
            .ToList();
    }

    public async Task<BufferPost> CreateAsync(BufferChannel channel, string text, DateTimeOffset dueAt, string? photoUrl, CancellationToken ct)
    {
        if (SocialWriter.PhotoChannels.Contains(channel.Service) && string.IsNullOrEmpty(photoUrl)) throw new BufferException($"{SocialWriter.Names(channel.Service)} needs a photo.");
        var assets = string.IsNullOrEmpty(photoUrl) ? "[]" : $"[{{ image: {{ url: {Str(photoUrl)} }} }}]";
        var metadata = channel.Service switch
        {
            "instagram" => " metadata: { instagram: { type: post, shouldShareToFeed: true } }",
            "facebook" => " metadata: { facebook: { type: post } }",
            _ => "",
        };
        using var doc = await SendAsync(
            $"mutation {{ createPost(input: {{ text: {Str(text)} channelId: {Str(channel.Id)} schedulingType: automatic mode: customScheduled dueAt: {Due(dueAt)} assets: {assets}{metadata} }}) {{ ... on PostActionSuccess {{ post {{ id status dueAt }} }} ... on MutationError {{ message }} }} }}",
            false, ct);
        var result = Success(doc, "createPost");
        var post = result.GetProperty("post");
        return new(Text(post, "id"), Text(post, "status"), Date(post, "dueAt"));
    }

    public async Task MoveAsync(string id, DateTimeOffset dueAt, CancellationToken ct)
    {
        using var doc = await SendAsync($"mutation {{ editPost(input: {{ id: {Str(id)} mode: customScheduled dueAt: {Due(dueAt)} }}) {{ ... on PostActionSuccess {{ post {{ id dueAt }} }} ... on MutationError {{ message }} }} }}", false, ct);
        Success(doc, "editPost");
    }

    public static bool Gone(BufferException ex) => ex.Message.Equals("Document not found", StringComparison.OrdinalIgnoreCase);

    public async Task DeleteAsync(string id, CancellationToken ct)
    {
        using var doc = await SendAsync($"mutation {{ deletePost(input: {{ id: {Str(id)} }}) {{ ... on DeletePostSuccess {{ id }} ... on MutationError {{ message }} }} }}", false, ct);
        Success(doc, "deletePost");
    }

    public async Task<BufferPostStatus> StatusAsync(string id, CancellationToken ct)
    {
        using var doc = await SendAsync($"query {{ post(input: {{ id: {Str(id)} }}) {{ id status sentAt externalLink error {{ message }} }} }}", true, ct);
        var post = doc.RootElement.GetProperty("data").GetProperty("post");
        if (post.ValueKind != JsonValueKind.Object) throw new BufferException("Buffer has no post with that id.");
        var error = post.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.Object ? Text(e, "message") : "";
        return new(Text(post, "id"), Text(post, "status"), Date(post, "sentAt"), Text(post, "externalLink") is { Length: > 0 } link ? link : null, error.Length > 0 ? error : null);
    }

    public async Task<IReadOnlyList<BufferMetrics>> MetricsAsync(DateTimeOffset since, CancellationToken ct)
    {
        var org = await OrganizationAsync(ct);
        using var doc = await SendAsync($"query {{ posts(first: 100, input: {{ organizationId: {Str(org)} filter: {{ status: [sent] dueAt: {{ start: {Due(since)} }} }} }}) {{ edges {{ node {{ id metrics {{ type value }} }} }} }} }}", true, ct);
        if (!doc.RootElement.GetProperty("data").TryGetProperty("posts", out var posts) || !posts.TryGetProperty("edges", out var edges) || edges.ValueKind != JsonValueKind.Array)
            throw new BufferException("Buffer sent an answer we could not read.");
        return [.. edges.EnumerateArray().Select(e => e.GetProperty("node")).Select(n => new BufferMetrics(Text(n, "id"),
            n.TryGetProperty("metrics", out var m) && m.ValueKind == JsonValueKind.Array
                ? m.EnumerateArray().Where(x => x.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Number).GroupBy(x => Text(x, "type")).ToDictionary(g => g.Key, g => g.First().GetProperty("value").GetDouble())
                : new Dictionary<string, double>()))];
    }

    public async Task<IReadOnlyDictionary<string, int>> WaitingAsync(CancellationToken ct)
    {
        var org = await OrganizationAsync(ct);
        using var doc = await SendAsync($"query {{ posts(first: 100, input: {{ organizationId: {Str(org)} filter: {{ status: [scheduled] }} }}) {{ edges {{ node {{ id channelId }} }} }} }}", true, ct);
        if (!doc.RootElement.GetProperty("data").TryGetProperty("posts", out var posts) || !posts.TryGetProperty("edges", out var edges) || edges.ValueKind != JsonValueKind.Array)
            throw new BufferException("Buffer sent an answer we could not read.");
        return edges.EnumerateArray().Select(e => Text(e.GetProperty("node"), "channelId")).Where(id => id.Length > 0)
            .GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
    }

    private async Task<string> OrganizationAsync(CancellationToken ct)
    {
        if (Organizations.TryGetValue(_o.ApiKey, out var cached)) return cached;
        using var doc = await SendAsync("query { account { organizations { id name } } }", true, ct);
        var first = doc.RootElement.GetProperty("data").GetProperty("account").GetProperty("organizations").EnumerateArray().Select(o => Text(o, "id")).FirstOrDefault(id => id.Length > 0)
            ?? throw new BufferException("This Buffer account has no organization.");
        return Organizations[_o.ApiKey] = first;
    }

    private static JsonElement Success(JsonDocument doc, string field)
    {
        var result = doc.RootElement.GetProperty("data").GetProperty(field);
        if (Text(result, "message") is { Length: > 0 } message) throw new BufferException(message);
        return result;
    }

    private async Task<JsonDocument> SendAsync(string query, bool retry, CancellationToken ct)
    {
        if (!Configured) throw new BufferException("Buffer is not set up yet.");
        var json = JsonSerializer.Serialize(new { query, variables = new { } });
        for (var attempt = 0; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, ApiUrl) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _o.ApiKey);
            HttpResponseMessage response;
            try { response = await http.SendAsync(request, ct); }
            catch (Exception ex) when (retry && attempt < RetryDelays.Length && (ex is HttpRequestException || ex is TaskCanceledException && !ct.IsCancellationRequested))
            {
                await Task.Delay(RetryDelays[attempt], ct);
                continue;
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException && !ct.IsCancellationRequested)
            {
                throw new BufferException("Buffer did not answer. Try again in a minute.");
            }
            using var _ = response;
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode) throw new BufferException($"Buffer answered with an error ({(int)response.StatusCode}).");
            JsonDocument doc;
            try { doc = JsonDocument.Parse(body); }
            catch (JsonException) { throw new BufferException("Buffer sent an answer we could not read."); }
            if (doc.RootElement.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Array && errors.GetArrayLength() > 0)
            {
                var error = errors[0];
                var code = error.TryGetProperty("extensions", out var ext) ? Text(ext, "code") : "";
                var message = code switch
                {
                    "UNAUTHORIZED" => "Buffer refused the API key. Check Buffer__ApiKey.",
                    "RATE_LIMIT_EXCEEDED" => "Buffer's daily limit was reached. Try again tomorrow.",
                    _ => Text(error, "message") is { Length: > 0 } m ? m : "Buffer refused the request.",
                };
                doc.Dispose();
                throw new BufferException(message);
            }
            return doc;
        }
    }

    private static string Due(DateTimeOffset at) => Str(at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));

    private static string Str(string value) => JsonSerializer.Serialize(value, Literal);

    private static string Text(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : string.Empty;

    private static bool Flag(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    private static DateTimeOffset? Date(JsonElement e, string name) =>
        DateTimeOffset.TryParse(Text(e, name), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d) ? d : null;
}
