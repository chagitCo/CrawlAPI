namespace CrawlDomain.Services;

public static class DomainLinkRatioCalculator
{
    public static decimal Calculate(int inDomainLinks, int totalLinks)
    {
        if (totalLinks <= 0 || inDomainLinks <= 0)
        {
            return 0m;
        }

        if (inDomainLinks > totalLinks)
        {
            throw new ArgumentOutOfRangeException(nameof(inDomainLinks), "In-domain links cannot exceed total links.");
        }

        return (decimal)inDomainLinks / totalLinks;
    }
}

