namespace CrawlDomain.Interfaces;

using CrawlDomain.Entities;

public interface IPageLinkRepository
{
    Task AddRangeAsync(IEnumerable<PageLink> links, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid sourcePageId, string normalizedTargetUrl, CancellationToken cancellationToken = default);
}
