using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;
using Microsoft.Extensions.Options;

namespace ForeverSky.Api.Assistant;

public class AnthropicChatModel(IOptions<LlmOptions> options) : IChatModel
{
    private readonly Lazy<AnthropicClient> _client = new(() => new AnthropicClient { ApiKey = options.Value.ApiKey });

    public async Task<ChatReply> SendAsync(ChatRequest request, CancellationToken ct)
    {
        var message = await _client.Value.Messages.Create(new MessageCreateParams
        {
            Model = request.Model,
            MaxTokens = request.MaxTokens,
            System = request.System,
            CacheControl = request.Cache ? new CacheControlEphemeral() : null,
            Thinking = request.Think ? null : NoThinking(request.Model),
            OutputConfig = new OutputConfig { Effort = request.Deep ? Effort.High : Effort.Low, Format = request.Schema is null ? null : new JsonOutputFormat { Schema = request.Schema } },
            Messages = [.. request.Turns.Select(ToParam)],
            Tools = [.. request.Tools.Select(t => (ToolUnion)new Tool
            {
                Name = t.Name,
                Description = t.Description,
                InputSchema = new() { Properties = t.Properties, Required = [.. t.Required] },
            })],
        }, ct);

        var text = string.Join("\n", message.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
        var calls = message.Content.Select(b => b.Value).OfType<ToolUseBlock>()
            .Select(t => new ChatToolCall(t.ID, t.Name, JsonSerializer.SerializeToElement(t.Input))).ToList();
        var usage = message.Usage;
        var input = usage.InputTokens + (long)Math.Ceiling((usage.CacheCreationInputTokens ?? 0) * 1.25 + (usage.CacheReadInputTokens ?? 0) * 0.1);
        return new ChatReply(text, calls, input, usage.OutputTokens, message.StopReason == "refusal", message, usage.CacheReadInputTokens ?? 0, usage.CacheCreationInputTokens ?? 0, message.StopReason?.Raw() ?? "");
    }

    public static ThinkingConfigParam NoThinking(string model) =>
        model.Contains("haiku", StringComparison.OrdinalIgnoreCase) ? new ThinkingConfigDisabled() : new ThinkingConfigBetweenTools();

    private static MessageParam ToParam(ChatTurn turn) => turn switch
    {
        UserTurn u => new UserMessageParam { Content = u.Text },
        ToolResultsTurn r => new UserMessageParam
        {
            Content = r.Results.Select(x => (ContentBlockParam)new ToolResultBlockParam { ToolUseID = x.Id, Content = x.Content, IsError = x.IsError }).ToList(),
        },
        AssistantTurn { Reply.Raw: Message raw } => new AssistantMessageParam { Content = raw.Content.Select(ToParam).OfType<ContentBlockParam>().ToList() },
        AssistantTurn a => new AssistantMessageParam { Content = a.Reply.Text },
        _ => throw new ArgumentOutOfRangeException(nameof(turn)),
    };

    private static ContentBlockParam? ToParam(ContentBlock block)
    {
        if (block.TryPickText(out var text)) return new TextBlockParam { Text = text.Text };
        if (block.TryPickThinking(out var thinking)) return new ThinkingBlockParam { Thinking = thinking.Thinking, Signature = thinking.Signature };
        if (block.TryPickRedactedThinking(out var redacted)) return new RedactedThinkingBlockParam { Data = redacted.Data };
        if (block.TryPickToolUse(out var tool)) return new ToolUseBlockParam { ID = tool.ID, Name = tool.Name, Input = tool.Input };
        return null;
    }
}
