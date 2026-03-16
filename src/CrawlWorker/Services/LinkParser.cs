namespace CrawlWorker.Services;

using AngleSharp.Html.Parser;
using CrawlDomain.ValueObjects;

public sealed class LinkParser : ILinkParser
{
    private readonly ILogger<LinkParser> _logger;
    private readonly HtmlParser _parser = new();

    public LinkParser(ILogger<LinkParser> logger)
    {
        _logger = logger;
    }

    public LinkParseResult Parse(string html, string baseUrl, string startHost)
    {
        _logger.LogInformation("LinkParser.Parse started. BaseUrl={BaseUrl}", baseUrl);
        var document = _parser.ParseDocument(html);
        var links = document.QuerySelectorAll("a[href]");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<DiscoveredLink>();

        foreach (var a in links)
        {
            var href = a.GetAttribute("href")?.Trim();
            if (string.IsNullOrEmpty(href))
                continue;
            if (!UrlInfo.TryResolve(baseUrl, href, out var urlInfo) || urlInfo is null)
                continue;
            if (!seen.Add(urlInfo.NormalizedUrl))
                continue;
            var isInDomain = string.Equals(urlInfo.Host, startHost, StringComparison.OrdinalIgnoreCase);
            list.Add(new DiscoveredLink(urlInfo.NormalizedUrl, isInDomain));
        }

        var inDomain = list.Count(l => l.IsInDomain);
        var total = list.Count;
        _logger.LogInformation("LinkParser.Parse finished. BaseUrl={BaseUrl}, LinksCount={Count}, InDomain={InDomain}", baseUrl, total, inDomain);
        return new LinkParseResult(list, inDomain, total);
    }
}
