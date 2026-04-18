namespace Shortly.Api.Models;

public sealed class DomainEntity
{
    public Guid Id { get; set; }

    public string Host { get; set; } = string.Empty;

    public int SortOrder { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset? DeletedAtUtc { get; set; }

    public List<ShortUrlEntity> ShortUrls { get; set; } = [];
}
