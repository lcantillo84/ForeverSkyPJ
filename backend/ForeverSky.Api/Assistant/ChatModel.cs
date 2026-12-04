using System.Text.Json;

namespace ForeverSky.Api.Assistant;

public record ChatToolSpec(string Name, string Description, Dictionary<string, JsonElement> Properties, IReadOnlyList<string> Required);

public record ChatToolCall(string Id, string Name, JsonElement Input);

public record ChatReply(string Text, IReadOnlyList<ChatToolCall> ToolCalls, long InputTokens, long OutputTokens, bool Refused, object? Raw = null, long CacheReadTokens = 0, long CacheWriteTokens = 0, string StopReason = "");

public record ChatToolResult(string Id, string Content, bool IsError);

public abstract record ChatTurn;
public record UserTurn(string Text) : ChatTurn;
public record AssistantTurn(ChatReply Reply) : ChatTurn;
public record ToolResultsTurn(IReadOnlyList<ChatToolResult> Results) : ChatTurn;

public record ChatRequest(string Model, string System, IReadOnlyList<ChatTurn> Turns, IReadOnlyList<ChatToolSpec> Tools, int MaxTokens, bool Deep = false, bool Cache = true, bool Think = true, Dictionary<string, JsonElement>? Schema = null);

public interface IChatModel
{
    Task<ChatReply> SendAsync(ChatRequest request, CancellationToken ct);
}
