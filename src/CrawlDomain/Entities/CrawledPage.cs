namespace CrawlDomain.Entities;

public sealed class CrawledPage
{
    public Guid Id { get; init; }

    public Guid JobId { get; init; }

    public Guid? ParentPageId { get; init; }

    public required string Url { get; init; }

    public required string NormalizedUrl { get; init; }

    public required string Host { get; init; }

    public int Depth { get; init; }

    public decimal DomainLinkRatio { get; private set; }

    public List<PageLink> OutgoingLinks { get; } = [];

    public void SetDomainLinkRatio(int inDomainLinks, int totalLinks)
    {
        if (totalLinks <= 0 || inDomainLinks <= 0)
        {
            DomainLinkRatio = 0m;
            return;
        }

        if (inDomainLinks > totalLinks)
        {
            throw new ArgumentOutOfRangeException(nameof(inDomainLinks), "In-domain links cannot exceed total links.");
        }

        DomainLinkRatio = (decimal)inDomainLinks / totalLinks;
    }
}

