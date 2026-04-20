namespace Shortly.Api.Contracts;

public sealed record ShortUrlResponse(
    Guid Id,
    string ShortCode,
    string ShortUrl,
    string Domain,
    string Url,
    bool WasReused,
    DateTimeOffset CreatedAtUtc);
