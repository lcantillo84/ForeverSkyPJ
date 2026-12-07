namespace ForeverSky.Domain.Social;

public enum SocialPostStatus
{
    Draft,
    Scheduled,
    Rejected,
    Posted,
    Failed,
    Approved,
}

public enum PhotoConsent
{
    Product,
    ClientOk,
}

public class SocialIdea
{
    public Guid Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool FromSky { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}

public class SocialPost
{
    public Guid Id { get; set; }
    public Guid? IdeaId { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public string Channels { get; set; } = string.Empty;
    public SocialPostStatus Status { get; set; }
    public string PhotoIdea { get; set; } = string.Empty;
    public Guid? PhotoId { get; set; }
    public string? RejectReason { get; set; }
    public string? BufferIds { get; set; }
    public string? Links { get; set; }
    public string? Error { get; set; }
    public int? Reactions { get; set; }
    public int? Comments { get; set; }
    public int? Shares { get; set; }
    public int? Impressions { get; set; }
    public int? Reach { get; set; }
    public DateTimeOffset? StatsAt { get; set; }
    public string? Story { get; set; }
    public string? Beat { get; set; }
    public string? Picture { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public List<SocialPostVersion> Versions { get; set; } = [];
}

public class SocialPostVersion
{
    public long Id { get; set; }
    public Guid PostId { get; set; }
    public int Number { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool ByOwner { get; set; }
    public string? Instruction { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class SocialPhoto
{
    public Guid Id { get; set; }
    public string ContentType { get; set; } = string.Empty;
    public PhotoConsent? Consent { get; set; }
    public byte[] Bytes { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
}

public class SocialLibraryPhoto
{
    public Guid Id { get; set; }
    public string ContentType { get; set; } = string.Empty;
    public PhotoConsent Consent { get; set; }
    public string Note { get; set; } = string.Empty;
    public byte[] Bytes { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
}
