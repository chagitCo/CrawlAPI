namespace CrawlWorker.Services;

public sealed record LinkParseResult(
    IReadOnlyList<DiscoveredLink> Links,
    int InDomainCount,
    int TotalCount);

public sealed record DiscoveredLink(string NormalizedUrl, bool IsInDomain);

public interface ILinkParser
{
    LinkParseResult Parse(string html, string baseUrl, string startHost);
}

public interface ICrawlCoordinator
{
    Task<IReadOnlyList<string>> GetLinksToQueueAsync(
        Guid jobId,
        IReadOnlyList<string> discoveredNormalizedUrls,
        int currentDepth,
        int maxDepth,
        int maxTotalPages,
        CancellationToken cancellationToken = default);
}
