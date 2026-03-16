namespace CrawlTests.Unit;

using CrawlApi.Dto;
using CrawlApi.Services;
using CrawlDomain.Entities;
using CrawlDomain.Enums;
using CrawlDomain.Interfaces;
using CrawlDomain.Messaging;
using Microsoft.AspNetCore.Http;
using Moq;

public sealed class CrawlJobApplicationServiceTests
{
    private readonly Mock<IHttpContextAccessor> _httpContextAccessor = new();
    private readonly Mock<ICrawlJobRepository> _jobRepository = new();
    private readonly Mock<ICrawledPageRepository> _pageRepository = new();
    private readonly Mock<ICrawlPagePublisher> _pagePublisher = new();
    private readonly CrawlJobApplicationService _service;

    public CrawlJobApplicationServiceTests()
    {
        _service = new CrawlJobApplicationService(
            _httpContextAccessor.Object,
            _jobRepository.Object,
            _pageRepository.Object,
            _pagePublisher.Object,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<CrawlJobApplicationService>.Instance);
    }

    [Fact]
    public async Task CreateJobAsync_ValidRequest_PersistsJobAndPublishesMessage()
    {
        CrawlJob? capturedJob = null;
        CrawlPageMessage? capturedMessage = null;
        _jobRepository.Setup(r => r.AddAsync(It.IsAny<CrawlJob>(), It.IsAny<CancellationToken>()))
            .Callback<CrawlJob, CancellationToken>((j, _) => capturedJob = j)
            .Returns(Task.CompletedTask);
        _pagePublisher.Setup(r => r.PublishAsync(It.IsAny<CrawlPageMessage>(), It.IsAny<CancellationToken>()))
            .Callback<CrawlPageMessage, CancellationToken>((m, _) => capturedMessage = m)
            .Returns(Task.CompletedTask);

        var response = await _service.CreateJobAsync(new CreateJobRequest("https://example.com/", 2));

        Assert.NotEqual(Guid.Empty, response.JobId);
        Assert.NotNull(capturedJob);
        Assert.Equal(response.JobId, capturedJob.Id);
        Assert.Equal("https://example.com/", capturedJob.Url);
        Assert.Equal(2, capturedJob.MaxDepth);
        Assert.Equal(1, capturedJob.PendingPages);
        Assert.Equal(CrawlJobStatus.Pending, capturedJob.Status);
        Assert.NotNull(capturedMessage);
        Assert.Equal(capturedJob.Id, capturedMessage.JobId);
        Assert.Equal("https://example.com/", capturedMessage.Url);
        Assert.Equal(0, capturedMessage.Depth);
        Assert.Equal(2, capturedMessage.MaxDepth);
    }

    [Fact]
    public async Task CreateJobAsync_Throws_WhenUrlEmpty()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.CreateJobAsync(new CreateJobRequest("", null)));
    }

    [Fact]
    public async Task CreateJobAsync_Throws_WhenUrlInvalid()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.CreateJobAsync(new CreateJobRequest("not-a-uri", null)));
    }

    [Fact]
    public async Task CreateJobAsync_Throws_WhenMaxDepthOutOfRange()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _service.CreateJobAsync(new CreateJobRequest("https://example.com/", -1)));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _service.CreateJobAsync(new CreateJobRequest("https://example.com/", 11)));
    }

    [Fact]
    public async Task GetJobSummaryAsync_ReturnsNull_WhenJobNotFound()
    {
        _jobRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CrawlJob?)null);
        var result = await _service.GetJobSummaryAsync(Guid.NewGuid());
        Assert.Null(result);
    }

    [Fact]
    public async Task GetJobSummaryAsync_ReturnsSummary_WhenJobExists()
    {
        var job = new CrawlJob
        {
            Id = Guid.NewGuid(),
            Url = "https://example.com/",
            MaxDepth = 2
        };
        job.AddStatusEntry(CrawlJobStatus.Pending, job.CreatedAt);
        job.MarkStarted(DateTimeOffset.UtcNow);
        job.MarkCompleted(DateTimeOffset.UtcNow);
        job.UpdateProgress(10, 10);
        _jobRepository.Setup(r => r.GetByIdAsync(job.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);

        var result = await _service.GetJobSummaryAsync(job.Id);

        Assert.NotNull(result);
        Assert.Equal(job.Id, result.JobId);
        Assert.Equal("https://example.com/", result.Url);
        Assert.Equal("Completed", result.Status);
        Assert.Equal(10, result.TotalPages);
        Assert.Equal(10, result.ProcessedPages);
    }

    [Fact]
    public async Task GetHistoryAsync_ReturnsPagedHistory()
    {
        var job = new CrawlJob
        {
            Id = Guid.NewGuid(),
            Url = "https://a.com/",
            MaxDepth = 2
        };
        job.AddStatusEntry(CrawlJobStatus.Pending, job.CreatedAt);
        job.MarkCompleted(DateTimeOffset.UtcNow);
        var jobs = new List<CrawlJob> { job };
        _jobRepository.Setup(r => r.GetHistoryOrderedByCreatedDescAsync(0, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(jobs);
        _jobRepository.Setup(r => r.GetHistoryCountAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var result = await _service.GetHistoryAsync(0, 20);

        Assert.Equal(1, result.TotalCount);
        Assert.Single(result.Items);
        Assert.Equal(jobs[0].Id, result.Items[0].JobId);
    }
}
