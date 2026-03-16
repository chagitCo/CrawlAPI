namespace CrawlInfrastructure.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using CrawlDomain.Entities;
using CrawlDomain.Interfaces;
using CrawlInfrastructure.Data;

public sealed class CrawlJobRepository : ICrawlJobRepository
{
    private readonly CrawlDbContext _db;
    private readonly ILogger<CrawlJobRepository> _logger;

    public CrawlJobRepository(CrawlDbContext db, ILogger<CrawlJobRepository> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<CrawlJob?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("GetByIdAsync started. JobId={JobId}", id);
        try
        {
            var job = await _db.Jobs
                .AsNoTracking()
                .Include(j => j.Pages)
                .FirstOrDefaultAsync(j => j.Id == id, cancellationToken)
                .ConfigureAwait(false);
            _logger.LogInformation("GetByIdAsync finished. JobId={JobId}, Found={Found}", id, job is not null);
            return job;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetByIdAsync failed. JobId={JobId}", id);
            throw;
        }
    }

    public async Task<IReadOnlyList<CrawlJob>> GetHistoryOrderedByCreatedDescAsync(int skip, int take, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("GetHistoryOrderedByCreatedDescAsync started. Skip={Skip}, Take={Take}", skip, take);
        try
        {
            var list = await _db.Jobs
                .AsNoTracking()
                .OrderByDescending(j => j.CreatedAt)
                .Skip(skip)
                .Take(take)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            _logger.LogInformation("GetHistoryOrderedByCreatedDescAsync finished. Skip={Skip}, Take={Take}, Count={Count}", skip, take, list.Count);
            return list;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetHistoryOrderedByCreatedDescAsync failed. Skip={Skip}, Take={Take}", skip, take);
            throw;
        }
    }

    public async Task<int> GetHistoryCountAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("GetHistoryCountAsync started.");
        try
        {
            var count = await _db.Jobs.CountAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("GetHistoryCountAsync finished. Count={Count}", count);
            return count;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetHistoryCountAsync failed.");
            throw;
        }
    }

    public async Task AddAsync(CrawlJob job, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("AddAsync started. JobId={JobId}, Url={Url}", job.Id, job.Url);
        try
        {
            await _db.Jobs.AddAsync(job, cancellationToken).ConfigureAwait(false);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("AddAsync finished. JobId={JobId}", job.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AddAsync failed. JobId={JobId}", job.Id);
            throw;
        }
    }

    public async Task UpdateAsync(CrawlJob job, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("UpdateAsync started. JobId={JobId}", job.Id);
        try
        {
            _db.Jobs.Attach(job);
            _db.Entry(job).State = EntityState.Modified;
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("UpdateAsync finished. JobId={JobId}", job.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "UpdateAsync failed. JobId={JobId}", job.Id);
            throw;
        }
    }

    public async Task<CrawlJob?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("GetByIdForUpdateAsync started. JobId={JobId}", id);
        try
        {
            var job = await _db.Jobs
                .Include(j => j.StatusEntries)
                .FirstOrDefaultAsync(j => j.Id == id, cancellationToken)
                .ConfigureAwait(false);
            _logger.LogInformation("GetByIdForUpdateAsync finished. JobId={JobId}, Found={Found}", id, job is not null);
            return job;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetByIdForUpdateAsync failed. JobId={JobId}", id);
            throw;
        }
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("SaveChangesAsync started.");
        try
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("SaveChangesAsync finished.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SaveChangesAsync failed.");
            throw;
        }
    }

    public async Task SetPendingPagesAsync(Guid jobId, int value, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("SetPendingPagesAsync started. JobId={JobId}, Value={Value}", jobId, value);
        try
        {
            var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken).ConfigureAwait(false);
            if (job is null)
            {
                _logger.LogWarning("SetPendingPagesAsync job not found. JobId={JobId}", jobId);
                return;
            }
            job.SetPendingPages(value);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("SetPendingPagesAsync finished. JobId={JobId}", jobId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SetPendingPagesAsync failed. JobId={JobId}", jobId);
            throw;
        }
    }

    public async Task<int> TryAddPendingPagesAsync(Guid jobId, int addCount, int maxTotalPages, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("TryAddPendingPagesAsync started. JobId={JobId}, AddCount={AddCount}, MaxTotalPages={MaxTotalPages}", jobId, addCount, maxTotalPages);
        try
        {
            var processedCount = await _db.Pages.CountAsync(p => p.JobId == jobId, cancellationToken).ConfigureAwait(false);
            var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken).ConfigureAwait(false);
            if (job is null)
            {
                _logger.LogWarning("TryAddPendingPagesAsync job not found. JobId={JobId}", jobId);
                return 0;
            }
            var added = job.TryAddPendingPages(addCount, processedCount, maxTotalPages);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("TryAddPendingPagesAsync finished. JobId={JobId}, Added={Added}, PendingPages={PendingPages}", jobId, added, job.PendingPages);
            return added;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "TryAddPendingPagesAsync failed. JobId={JobId}", jobId);
            throw;
        }
    }

    public async Task<int> DecrementPendingPagesAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("DecrementPendingPagesAsync started. JobId={JobId}", jobId);
        try
        {
            var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken).ConfigureAwait(false);
            if (job is null)
            {
                _logger.LogWarning("DecrementPendingPagesAsync job not found. JobId={JobId}", jobId);
                return -1;
            }
            var newValue = job.DecrementPendingPages();
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("DecrementPendingPagesAsync finished. JobId={JobId}, NewPendingPages={NewPendingPages}", jobId, newValue);
            return newValue;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DecrementPendingPagesAsync failed. JobId={JobId}", jobId);
            throw;
        }
    }
}
