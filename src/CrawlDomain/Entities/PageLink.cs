namespace CrawlDomain.Entities;

public sealed class PageLink
{
    public Guid Id { get; init; }

    public Guid SourcePageId { get; init; }

    public required string TargetUrl { get; init; }

    public required string NormalizedTargetUrl { get; init; }

    public bool IsWithinDomain { get; init; }
}

