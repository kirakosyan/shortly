namespace Shortly.Api.Services;

public static class ShortLinkNormalizer
{
    public static bool TryNormalizeUrl(string input, out string normalizedUrl)
    {
        normalizedUrl = string.Empty;

        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        if (!Uri.TryCreate(input.Trim(), UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        normalizedUrl = uri.AbsoluteUri;
        return true;
    }

    public static bool TryNormalizeDomain(string input, out string normalizedDomain)
    {
        normalizedDomain = string.Empty;

        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var candidate = input.Trim();
        if (candidate.Contains("://", StringComparison.Ordinal))
        {
            return false;
        }

        if (!Uri.TryCreate($"https://{candidate}", UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (!string.Equals(uri.AbsolutePath, "/", StringComparison.Ordinal) ||
            !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment))
        {
            return false;
        }

        normalizedDomain = uri.IsDefaultPort
            ? uri.Host.ToLowerInvariant()
            : uri.Authority.ToLowerInvariant();

        return !string.IsNullOrWhiteSpace(normalizedDomain);
    }

    public static string BuildPublicShortUrl(string scheme, string domain, string shortCode)
    {
        return $"{scheme}://{domain}/c/{shortCode}";
    }
}
