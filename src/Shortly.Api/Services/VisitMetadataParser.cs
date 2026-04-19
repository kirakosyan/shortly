using System.Text.RegularExpressions;

namespace Shortly.Api.Services;

public sealed record CapturedVisitMetadata(
    string? RemoteIp,
    string? UserAgent,
    string? Referrer,
    string? AcceptLanguage,
    string? DeviceType,
    string? BrowserName,
    string? BrowserVersion,
    string? OperatingSystem,
    bool IsBot);

public static partial class VisitMetadataParser
{
    public static CapturedVisitMetadata Capture(
        string? remoteIp,
        string? userAgent,
        string? referrer,
        string? acceptLanguage)
    {
        var normalizedUserAgent = TrimToLength(userAgent, 512);
        var normalizedReferrer = TrimToLength(referrer, 2048);
        var normalizedAcceptLanguage = TrimToLength(acceptLanguage, 256);
        var normalizedIp = TrimToLength(remoteIp, 64);
        var browser = ParseBrowser(normalizedUserAgent);
        var operatingSystem = ParseOperatingSystem(normalizedUserAgent);
        var isBot = DetectBot(normalizedUserAgent);
        var deviceType = ParseDeviceType(normalizedUserAgent, isBot);

        return new CapturedVisitMetadata(
            normalizedIp,
            normalizedUserAgent,
            normalizedReferrer,
            normalizedAcceptLanguage,
            deviceType,
            browser.Name,
            browser.Version,
            operatingSystem,
            isBot);
    }

    public static string? ReadReferrerHost(string? referrer)
    {
        if (string.IsNullOrWhiteSpace(referrer))
        {
            return null;
        }

        return Uri.TryCreate(referrer, UriKind.Absolute, out var uri)
            ? uri.Host
            : null;
    }

    private static (string? Name, string? Version) ParseBrowser(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return (null, null);
        }

        var candidates = new (string Name, string Token)[]
        {
            ("Microsoft Edge", "Edg/"),
            ("Opera", "OPR/"),
            ("Samsung Internet", "SamsungBrowser/"),
            ("Google Chrome", "Chrome/"),
            ("Mozilla Firefox", "Firefox/"),
            ("Safari", "Version/"),
            ("Internet Explorer", "MSIE "),
            ("Internet Explorer", "rv:")
        };

        foreach (var candidate in candidates)
        {
            var version = ExtractVersion(userAgent, candidate.Token);
            if (!string.IsNullOrWhiteSpace(version))
            {
                if (candidate.Name == "Safari" &&
                    (userAgent.Contains("Chrome/", StringComparison.OrdinalIgnoreCase) ||
                     userAgent.Contains("Edg/", StringComparison.OrdinalIgnoreCase) ||
                     userAgent.Contains("OPR/", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                if (candidate.Name == "Google Chrome" &&
                    (userAgent.Contains("Edg/", StringComparison.OrdinalIgnoreCase) ||
                     userAgent.Contains("OPR/", StringComparison.OrdinalIgnoreCase) ||
                     userAgent.Contains("SamsungBrowser/", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                return (candidate.Name, version);
            }
        }

        return (null, null);
    }

    private static string? ParseOperatingSystem(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return null;
        }

        var loweredUserAgent = userAgent.ToLowerInvariant();

        if (loweredUserAgent.Contains("windows nt", StringComparison.Ordinal))
        {
            return "Windows";
        }

        if (loweredUserAgent.Contains("iphone", StringComparison.Ordinal) ||
            loweredUserAgent.Contains("ipad", StringComparison.Ordinal))
        {
            return "iOS";
        }

        if (loweredUserAgent.Contains("android", StringComparison.Ordinal))
        {
            return "Android";
        }

        if (loweredUserAgent.Contains("mac os x", StringComparison.Ordinal) ||
            loweredUserAgent.Contains("macintosh", StringComparison.Ordinal))
        {
            return "macOS";
        }

        if (loweredUserAgent.Contains("cros", StringComparison.Ordinal))
        {
            return "Chrome OS";
        }

        if (loweredUserAgent.Contains("linux", StringComparison.Ordinal))
        {
            return "Linux";
        }

        return null;
    }

    private static string? ParseDeviceType(string? userAgent, bool isBot)
    {
        if (isBot)
        {
            return "Bot";
        }

        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return null;
        }

        var loweredUserAgent = userAgent.ToLowerInvariant();

        if (loweredUserAgent.Contains("ipad", StringComparison.Ordinal) ||
            loweredUserAgent.Contains("tablet", StringComparison.Ordinal) ||
            loweredUserAgent.Contains("sm-t", StringComparison.Ordinal))
        {
            return "Tablet";
        }

        if (loweredUserAgent.Contains("mobi", StringComparison.Ordinal) ||
            loweredUserAgent.Contains("iphone", StringComparison.Ordinal) ||
            loweredUserAgent.Contains("android", StringComparison.Ordinal))
        {
            return "Mobile";
        }

        return "Desktop";
    }

    private static bool DetectBot(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return false;
        }

        return BotPattern().IsMatch(userAgent);
    }

    private static string? ExtractVersion(string value, string token)
    {
        var index = value.IndexOf(token, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return null;
        }

        var versionStart = index + token.Length;
        if (versionStart >= value.Length)
        {
            return null;
        }

        var versionBuilder = new List<char>();
        for (var current = versionStart; current < value.Length; current++)
        {
            var character = value[current];
            if (char.IsDigit(character) || character == '.')
            {
                versionBuilder.Add(character);
                continue;
            }

            break;
        }

        return versionBuilder.Count == 0
            ? null
            : new string(versionBuilder.ToArray());
    }

    private static string? TrimToLength(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }

    [GeneratedRegex("bot|spider|crawl|slurp|bingpreview|headless|phantomjs|wget|curl|python-requests|node-fetch", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BotPattern();
}
