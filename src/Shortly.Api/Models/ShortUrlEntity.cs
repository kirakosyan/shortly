namespace Shortly.Api.Models;

public sealed class ShortUrlEntity
{
    public Guid Id { get; set; }

    public Guid DomainId { get; set; }

    public DomainEntity Domain { get; set; } = null!;

    public string OriginalUrl { get; set; } = string.Empty;

    public string OriginalUrlHash { get; set; } = string.Empty;

    public string ShortCode { get; set; } = string.Empty;

    public string? CreatedByObjectId { get; set; }

    public string? CreatedByDisplayName { get; set; }

    public string? CreatedByEmail { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset? DeletedAtUtc { get; set; }

    public List<UrlVisitEntity> Visits { get; set; } = [];
}
