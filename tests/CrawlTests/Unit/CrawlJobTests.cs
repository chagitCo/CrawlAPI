namespace CrawlTests.Unit;

using CrawlDomain.Entities;
using CrawlDomain.Enums;

public sealed class CrawlJobTests
{
    [Fact]
    public void SetPendingPages_SetsValue()
    {
        var job = CreateJob();
        job.SetPendingPages(5);
        Assert.Equal(5, job.PendingPages);
    }

    [Fact]
    public void SetPendingPages_Throws_WhenNegative()
    {
        var job = CreateJob();
        Assert.Throws<ArgumentOutOfRangeException>(() => job.SetPendingPages(-1));
    }

    [Fact]
    public void TryAddPendingPages_AddsUpToHeadroom()
    {
        var job = CreateJob();
        job.SetPendingPages(1);
        var added = job.TryAddPendingPages(10, 0, 10);
        Assert.Equal(9, added); // headroom = 10 - 0 - 1 = 9
        Assert.Equal(10, job.PendingPages);
    }

    [Fact]
    public void TryAddPendingPages_ReturnsZero_WhenNoHeadroom()
    {
        var job = CreateJob();
        job.SetPendingPages(10);
        var added = job.TryAddPendingPages(5, 0, 10);
        Assert.Equal(0, added);
        Assert.Equal(10, job.PendingPages);
    }

    [Fact]
    public void TryAddPendingPages_ReturnsZero_WhenAddCountZero()
    {
        var job = CreateJob();
        job.SetPendingPages(1);
        var added = job.TryAddPendingPages(0, 0, 200);
        Assert.Equal(0, added);
        Assert.Equal(1, job.PendingPages);
    }

    [Fact]
    public void DecrementPendingPages_DecrementsAndReturnsNewValue()
    {
        var job = CreateJob();
        job.SetPendingPages(3);
        Assert.Equal(2, job.DecrementPendingPages());
        Assert.Equal(1, job.DecrementPendingPages());
        Assert.Equal(0, job.DecrementPendingPages());
        Assert.Equal(0, job.DecrementPendingPages()); // no longer decrements below 0
    }

    [Fact]
    public void MarkStarted_SetsRunning_WhenPending()
    {
        var job = CreateJob();
        var at = DateTimeOffset.UtcNow;
        job.MarkStarted(at);
        Assert.Equal(CrawlJobStatus.Running, job.Status);
        Assert.Equal(at, job.StartedAt);
        Assert.Equal(2, job.StatusEntries.Count); // Pending (from CreateJob) + Running
        Assert.Equal(CrawlJobStatus.Running, job.StatusEntries[^1].Status);
    }

    [Fact]
    public void MarkStarted_NoOp_WhenNotPending()
    {
        var job = CreateJob();
        job.MarkStarted(DateTimeOffset.UtcNow);
        job.MarkStarted(DateTimeOffset.UtcNow.AddSeconds(1)); // no-op
        Assert.Equal(2, job.StatusEntries.Count); // still only Pending + Running
    }

    [Fact]
    public void MarkCompleted_SetsCompleted()
    {
        var job = CreateJob();
        job.MarkStarted(DateTimeOffset.UtcNow);
        var at = DateTimeOffset.UtcNow;
        job.MarkCompleted(at);
        Assert.Equal(CrawlJobStatus.Completed, job.Status);
        Assert.Equal(at, job.CompletedAt);
    }

    [Fact]
    public void MarkFailed_SetsFailedAndReason()
    {
        var job = CreateJob();
        var at = DateTimeOffset.UtcNow;
        job.MarkFailed("Something broke", at);
        Assert.Equal(CrawlJobStatus.Failed, job.Status);
        Assert.Equal("Something broke", job.FailureReason);
        Assert.Equal(at, job.CompletedAt);
    }

    [Fact]
    public void UpdateProgress_SetsTotalAndProcessed()
    {
        var job = CreateJob();
        job.UpdateProgress(100, 50);
        Assert.Equal(100, job.TotalPages);
        Assert.Equal(50, job.ProcessedPages);
    }

    [Fact]
    public void UpdateProgress_Throws_WhenProcessedExceedsTotal()
    {
        var job = CreateJob();
        Assert.Throws<ArgumentOutOfRangeException>(() => job.UpdateProgress(10, 11));
    }

    [Fact]
    public void AddStatusEntry_AddsEntry()
    {
        var job = CreateJob();
        var at = DateTimeOffset.UtcNow;
        job.AddStatusEntry(CrawlJobStatus.Running, at);
        Assert.Equal(2, job.StatusEntries.Count); // Pending (from CreateJob) + Running
        var runningEntry = job.StatusEntries.First(e => e.Status == CrawlJobStatus.Running);
        Assert.Equal(job.Id, runningEntry.JobId);
        Assert.Equal(at, runningEntry.CreatedAt);
    }

    private static CrawlJob CreateJob()
    {
        var job = new CrawlJob
        {
            Id = Guid.NewGuid(),
            Url = "https://example.com/",
            MaxDepth = 2
        };
        job.AddStatusEntry(CrawlJobStatus.Pending, job.CreatedAt);
        return job;
    }
}
