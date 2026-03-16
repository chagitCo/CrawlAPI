namespace CrawlDomain.ValueObjects;

public sealed class UrlInfo : IEquatable<UrlInfo>
{
    private UrlInfo(string originalUrl, string normalizedUrl, string host)
    {
        OriginalUrl = originalUrl;
        NormalizedUrl = normalizedUrl;
        Host = host;
    }

    public string OriginalUrl { get; }

    public string NormalizedUrl { get; }

    public string Host { get; }

    /// <summary>Resolves a possibly relative href against a base URL. Returns false for non-http(s) schemes (mailto, tel, javascript, etc.).</summary>
    public static bool TryResolve(string baseUrl, string href, out UrlInfo? urlInfo)
    {
        urlInfo = null;
        if (string.IsNullOrWhiteSpace(href) || string.IsNullOrWhiteSpace(baseUrl))
            return false;
        href = href.Trim();
        if (href.StartsWith("#", StringComparison.Ordinal) || href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)
            || href.StartsWith("tel:", StringComparison.OrdinalIgnoreCase) || href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
            return false;
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri))
            return false;
        if (!Uri.TryCreate(baseUri, href, out var absoluteUri))
            return false;
        return TryCreate(absoluteUri.ToString(), out urlInfo);
    }

    public static bool TryCreate(string url, out UrlInfo? urlInfo)
    {
        urlInfo = null;

        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (uri.Scheme is not ("http" or "https"))
        {
            return false;
        }

        var builder = new UriBuilder(uri)
        {
            Fragment = string.Empty
        };

        var normalized = builder.Uri.ToString();
        var host = builder.Host.ToLowerInvariant();

        urlInfo = new UrlInfo(url, normalized, host);
        return true;
    }

    public bool Equals(UrlInfo? other)
    {
        if (ReferenceEquals(null, other))
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return string.Equals(NormalizedUrl, other.NormalizedUrl, StringComparison.OrdinalIgnoreCase);
    }

    public override bool Equals(object? obj) => Equals(obj as UrlInfo);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(NormalizedUrl);
}

