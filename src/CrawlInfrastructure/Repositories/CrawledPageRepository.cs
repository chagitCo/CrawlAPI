namespace CrawlInfrastructure.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using CrawlDomain.Entities;
using CrawlDomain.Interfaces;
using CrawlInfrastructure.Data;

public sealed class CrawledPageRepository : ICrawledPageRepository
{
    private readonly CrawlDbContext _db;
    private readonly ILogger<CrawledPageRepository> _logger;

    public CrawledPageRepository(CrawlDbContext db, ILogger<CrawledPageRepository> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<CrawledPage?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("GetByIdAsync started. PageId={PageId}", id);
        try
        {
            var page = await _db.Pages
                .AsNoTracking()
                .Include(p => p.OutgoingLinks)
                .FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
                .ConfigureAwait(false);
            _logger.LogInformation("GetByIdAsync finished. PageId={PageId}, Found={Found}", id, page is not null);
            return page;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetByIdAsync failed. PageId={PageId}", id);
            throw;
        }
    }

    public async Task<IReadOnlyList<CrawledPage>> GetByJobIdWithLinksAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("GetByJobIdWithLinksAsync started. JobId={JobId}", jobId);
        try
        {
            var list = await _db.Pages
                .AsNoTracking()
                .Where(p => p.JobId == jobId)
                .Include(p => p.OutgoingLinks)
                .OrderBy(p => p.Depth)
                .ThenBy(p => p.NormalizedUrl)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            _logger.LogInformation("GetByJobIdWithLinksAsync finished. JobId={JobId}, Count={Count}", jobId, list.Count);
            return list;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetByJobIdWithLinksAsync failed. JobId={JobId}", jobId);
            throw;
        }
    }

    public async Task<bool> ExistsByJobAndNormalizedUrlAsync(Guid jobId, string normalizedUrl, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("ExistsByJobAndNormalizedUrlAsync started. JobId={JobId}", jobId);
        try
        {
            var exists = await _db.Pages
                .AnyAsync(p => p.JobId == jobId && p.NormalizedUrl == normalizedUrl, cancellationToken)
                .ConfigureAwait(false);
            _logger.LogInformation("ExistsByJobAndNormalizedUrlAsync finished. JobId={JobId}, Exists={Exists}", jobId, exists);
            return exists;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ExistsByJobAndNormalizedUrlAsync failed. JobId={JobId}", jobId);
            throw;
        }
    }

    public async Task AddAsync(CrawledPage page, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("AddAsync started. PageId={PageId}, JobId={JobId}", page.Id, page.JobId);
        try
        {
            await _db.Pages.AddAsync(page, cancellationToken).ConfigureAwait(false);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("AddAsync finished. PageId={PageId}", page.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AddAsync failed. PageId={PageId}, JobId={JobId}", page.Id, page.JobId);
            throw;
        }
    }

    public async Task AddPageAndLinksAsync(CrawledPage page, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("AddPageAndLinksAsync started. PageId={PageId}, JobId={JobId}, LinksCount={LinksCount}", page.Id, page.JobId, page.OutgoingLinks.Count);
        try
        {
            await _db.Pages.AddAsync(page, cancellationToken).ConfigureAwait(false);
            if (page.OutgoingLinks.Count > 0)
            {
                await _db.Links.AddRangeAsync(page.OutgoingLinks, cancellationToken).ConfigureAwait(false);
            }

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("AddPageAndLinksAsync finished. PageId={PageId}", page.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AddPageAndLinksAsync failed. PageId={PageId}, JobId={JobId}", page.Id, page.JobId);
            throw;
        }
    }
}
