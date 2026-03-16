namespace CrawlDomain.Entities;

using CrawlDomain.Enums;

/// <summary>Records one status transition for a crawl job with the time it occurred.</summary>
public sealed class CrawlJobStatusEntry
{
    public Guid Id { get; init; }

    public Guid JobId { get; init; }

    public CrawlJobStatus Status { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
}
