namespace CrawlDomain.Messaging;

/// <summary>One message = one URL to crawl. Enables distributed workers and parallel processing.</summary>
public sealed record CrawlPageMessage(
    Guid JobId,
    string Url,
    int Depth,
    Guid? ParentPageId,
    int MaxDepth,
    Guid? ActivityId = null);
