namespace ForeverSky.Api.Assistant;

public enum ModelTier
{
    Light,
    Standard,
    Smart,
}

public record ModelPrice(decimal InputPerMillion, decimal OutputPerMillion);

public class LlmOptions
{
    public const string SectionName = "Llm";

    public string ApiKey { get; set; } = string.Empty;
    public string Light { get; set; } = "claude-haiku-5-5";
    public string Standard { get; set; } = "claude-sonnet-5-5";
    public string Smart { get; set; } = "claude-opus-5-5";
    public decimal MonthlyCapUsd { get; set; } = 5m;
    public int MaxRounds { get; set; } = 6;
    public int MaxLookups { get; set; } = 8;
    public int MaxToolResultChars { get; set; } = 6000;
    public int MaxOutputTokens { get; set; } = 4000;
    public int TimeoutSeconds { get; set; } = 90;
    public Dictionary<string, ModelPrice> Prices { get; set; } = new()
    {
        ["claude-haiku-5-5"] = new(0.10m, 0.50m),
        ["claude-sonnet-5-5"] = new(2m, 10m),
        ["claude-opus-5-5"] = new(4m, 20m),
    };

    public string Model(ModelTier tier) => tier switch
    {
        ModelTier.Light => Light,
        ModelTier.Smart => Smart,
        _ => Standard,
    };

    public decimal Cost(string model, long inputTokens, long outputTokens) =>
        Prices.TryGetValue(model, out var p) ? (inputTokens * p.InputPerMillion + outputTokens * p.OutputPerMillion) / 1_000_000m : 0m;
}
