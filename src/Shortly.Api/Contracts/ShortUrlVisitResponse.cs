namespace Shortly.Api.Contracts;

public sealed record ShortUrlVisitResponse(
    Guid Id,
    DateTimeOffset VisitedAtUtc,
    string? RemoteIp,
    string? DeviceType,
    string? BrowserName,
    string? BrowserVersion,
    string? OperatingSystem,
    string? AcceptLanguage,
    string? Referrer,
    string? ReferrerHost,
    string? UserAgent,
    bool IsBot);
