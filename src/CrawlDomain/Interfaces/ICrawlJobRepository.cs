namespace CrawlDomain.Interfaces;

using CrawlDomain.Entities;

public interface ICrawlJobRepository
{
    Task<CrawlJob?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CrawlJob>> GetHistoryOrderedByCreatedDescAsync(int skip, int take, CancellationToken cancellationToken = default);

    Task<int> GetHistoryCountAsync(CancellationToken cancellationToken = default);

    Task AddAsync(CrawlJob job, CancellationToken cancellationToken = default);

    Task UpdateAsync(CrawlJob job, CancellationToken cancellationToken = default);

    Task<CrawlJob?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Sets PendingPages for the job (e.g. 1 when starting).</summary>
    Task SetPendingPagesAsync(Guid jobId, int value, CancellationToken cancellationToken = default);

    /// <summary>Atomically add up to addCount to PendingPages, capped so processed + pending &lt;= maxTotalPages. Returns actual number added.</summary>
    Task<int> TryAddPendingPagesAsync(Guid jobId, int addCount, int maxTotalPages, CancellationToken cancellationToken = default);

    /// <summary>Decrement PendingPages by 1. Returns the new value (0 = job should be finalized).</summary>
    Task<int> DecrementPendingPagesAsync(Guid jobId, CancellationToken cancellationToken = default);
}
