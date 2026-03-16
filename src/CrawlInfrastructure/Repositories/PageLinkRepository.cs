namespace CrawlInfrastructure.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using CrawlDomain.Entities;
using CrawlDomain.Interfaces;
using CrawlInfrastructure.Data;

public sealed class PageLinkRepository : IPageLinkRepository
{
    private readonly CrawlDbContext _db;
    private readonly ILogger<PageLinkRepository> _logger;

    public PageLinkRepository(CrawlDbContext db, ILogger<PageLinkRepository> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task AddRangeAsync(IEnumerable<PageLink> links, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("AddRangeAsync started.");
        try
        {
            await _db.Links.AddRangeAsync(links, cancellationToken).ConfigureAwait(false);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("AddRangeAsync finished.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AddRangeAsync failed.");
            throw;
        }
    }

    public async Task<bool> ExistsAsync(Guid sourcePageId, string normalizedTargetUrl, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("ExistsAsync started. SourcePageId={SourcePageId}", sourcePageId);
        try
        {
            var exists = await _db.Links
                .AnyAsync(l => l.SourcePageId == sourcePageId && l.NormalizedTargetUrl == normalizedTargetUrl, cancellationToken)
                .ConfigureAwait(false);
            _logger.LogInformation("ExistsAsync finished. SourcePageId={SourcePageId}, Exists={Exists}", sourcePageId, exists);
            return exists;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ExistsAsync failed. SourcePageId={SourcePageId}", sourcePageId);
            throw;
        }
    }
}
