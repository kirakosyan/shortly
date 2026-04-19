namespace Shortly.Api.Models;

public sealed class UrlVisitEntity
{
    public Guid Id { get; set; }

    public Guid ShortUrlId { get; set; }

    public ShortUrlEntity ShortUrl { get; set; } = null!;

    public DateTimeOffset VisitedAtUtc { get; set; }

    public string? RemoteIp { get; set; }

    public string? UserAgent { get; set; }

    public string? Referrer { get; set; }

    public string? AcceptLanguage { get; set; }

    public string? DeviceType { get; set; }

    public string? BrowserName { get; set; }

    public string? BrowserVersion { get; set; }

    public string? OperatingSystem { get; set; }

    public bool IsBot { get; set; }
}
