namespace CrawlDomain.Entities;

using CrawlDomain.Enums;

public sealed class CrawlJob
{
    public Guid Id { get; init; }

    public required string Url { get; init; }

    public int MaxDepth { get; init; } = 2;

    public CrawlJobStatus Status { get; private set; } = CrawlJobStatus.Pending;

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public string? FailureReason { get; private set; }

    public int TotalPages { get; private set; }

    public int ProcessedPages { get; private set; }

    /// <summary>Number of pages currently in the queue or being processed. When this reaches 0, the job is done.</summary>
    public int PendingPages { get; private set; }

    public List<CrawledPage> Pages { get; } = [];

    public List<CrawlJobStatusEntry> StatusEntries { get; } = [];

    /// <summary>Records a status transition. Call when creating a job (Pending) or when status changes.</summary>
    public void AddStatusEntry(CrawlJobStatus status, DateTimeOffset createdAt)
    {
        StatusEntries.Add(new CrawlJobStatusEntry
        {
            Id = Guid.NewGuid(),
            JobId = Id,
            Status = status,
            CreatedAt = createdAt
        });
    }

    public void MarkStarted(DateTimeOffset startedAt)
    {
        if (Status != CrawlJobStatus.Pending)
        {
            return;
        }

        AddStatusEntry(CrawlJobStatus.Running, startedAt);
        Status = CrawlJobStatus.Running;
        StartedAt = startedAt;
    }

    public void MarkCompleted(DateTimeOffset completedAt)
    {
        if (Status is not (CrawlJobStatus.Running or CrawlJobStatus.Pending))
        {
            return;
        }

        AddStatusEntry(CrawlJobStatus.Completed, completedAt);
        Status = CrawlJobStatus.Completed;
        CompletedAt = completedAt;
    }

    public void MarkFailed(string reason, DateTimeOffset failedAt)
    {
        AddStatusEntry(CrawlJobStatus.Failed, failedAt);
        Status = CrawlJobStatus.Failed;
        FailureReason = reason;
        CompletedAt = failedAt;
    }

    public void UpdateProgress(int totalPages, int processedPages)
    {
        if (totalPages < 0 || processedPages < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalPages), "Page counts must be non-negative.");
        }

        if (processedPages > totalPages)
        {
            throw new ArgumentOutOfRangeException(nameof(processedPages), "Processed pages cannot exceed total pages.");
        }

        TotalPages = totalPages;
        ProcessedPages = processedPages;
    }

    /// <summary>Sets PendingPages (e.g. to 1 when job starts with the initial URL).</summary>
    public void SetPendingPages(int value)
    {
        if (value < 0)
            throw new ArgumentOutOfRangeException(nameof(value), "PendingPages cannot be negative.");
        PendingPages = value;
    }

    /// <summary>Increments PendingPages by up to <paramref name="addCount"/>, capping so total work does not exceed <paramref name="maxTotalPages"/>.</summary>
    /// <returns>Actual number added.</returns>
    public int TryAddPendingPages(int addCount, int currentProcessedCount, int maxTotalPages)
    {
        if (addCount <= 0) return 0;
        var headroom = maxTotalPages - currentProcessedCount - PendingPages;
        if (headroom <= 0) return 0;
        var toAdd = Math.Min(addCount, headroom);
        PendingPages += toAdd;
        return toAdd;
    }

    /// <summary>Decrements PendingPages by 1. Call when a worker finishes processing one URL.</summary>
    /// <returns>The new PendingPages value (0 means this was the last page; finalize job).</returns>
    public int DecrementPendingPages()
    {
        if (PendingPages > 0)
            PendingPages--;
        return PendingPages;
    }
}

