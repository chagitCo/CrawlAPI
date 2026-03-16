namespace CrawlDomain.Interfaces;

using CrawlDomain.Entities;

public interface ICrawledPageRepository
{
    Task<CrawledPage?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CrawledPage>> GetByJobIdWithLinksAsync(Guid jobId, CancellationToken cancellationToken = default);

    Task<bool> ExistsByJobAndNormalizedUrlAsync(Guid jobId, string normalizedUrl, CancellationToken cancellationToken = default);

    Task AddAsync(CrawledPage page, CancellationToken cancellationToken = default);

    Task AddPageAndLinksAsync(CrawledPage page, CancellationToken cancellationToken = default);
}
