namespace ForeverSky.Domain.Social;

public enum StudioFactCategory
{
    Studio,
    Chains,
    Metals,
    Prices,
    Aftercare,
    Events,
    Parties,
    GiftCards,
    Examples,
}

public class StudioFact
{
    public Guid Id { get; set; }
    public StudioFactCategory Category { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; set; }
}
