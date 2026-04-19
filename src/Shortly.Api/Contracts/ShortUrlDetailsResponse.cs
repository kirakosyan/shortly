namespace Shortly.Api.Contracts;

public sealed record ShortUrlDetailsResponse(
    Guid Id,
    string ShortCode,
    string ShortUrl,
    string Domain,
    string Url,
    DateTimeOffset CreatedAtUtc,
    string CreatedByDisplayName,
    string CreatedByEmail,
    int TotalClicks,
    int UniqueVisitors,
    DateTimeOffset? LastVisitedAtUtc,
    IReadOnlyList<ShortUrlVisitResponse> Visits);
