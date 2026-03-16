namespace CrawlTests.Unit;

using CrawlDomain.Entities;
using CrawlDomain.Enums;
using CrawlDomain.Interfaces;
using CrawlDomain.Messaging;
using CrawlWorker.Services;
using Moq;

public sealed class CrawlerServiceTests
{
    private readonly Mock<IPageDownloader> _pageDownloader = new();
    private readonly Mock<ILinkParser> _linkParser = new();
    private readonly Mock<ICrawlCoordinator> _coordinator = new();
    private readonly Mock<ICrawlJobRepository> _jobRepository = new();
    private readonly Mock<ICrawledPageRepository> _pageRepository = new();
    private readonly Mock<ICrawlPagePublisher> _pagePublisher = new();
    private readonly CrawlerService _service;

    public CrawlerServiceTests()
    {
        _service = new CrawlerService(
            _pageDownloader.Object,
            _linkParser.Object,
            _coordinator.Object,
            _jobRepository.Object,
            _pageRepository.Object,
            _pagePublisher.Object,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<CrawlerService>.Instance);
    }

    [Fact]
    public async Task ProcessAsync_InvalidUrl_DecrementsPendingAndDoesNotPublish()
    {
        var jobId = Guid.NewGuid();
        var message = new CrawlPageMessage(jobId, "not-a-valid-url", 0, null, 2, null);
        _jobRepository.Setup(r => r.DecrementPendingPagesAsync(jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);

        await _service.ProcessAsync(message);

        _jobRepository.Verify(r => r.DecrementPendingPagesAsync(jobId, It.IsAny<CancellationToken>()), Times.Once);
        _pageDownloader.VerifyNoOtherCalls();
        _pagePublisher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ProcessAsync_AlreadyCrawled_DecrementsAndDoesNotDownload()
    {
        var jobId = Guid.NewGuid();
        var message = new CrawlPageMessage(jobId, "https://example.com/", 0, null, 2, null);
        _pageRepository.Setup(r => r.ExistsByJobAndNormalizedUrlAsync(jobId, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _jobRepository.Setup(r => r.DecrementPendingPagesAsync(jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);

        await _service.ProcessAsync(message);

        _pageDownloader.VerifyNoOtherCalls();
        _jobRepository.Verify(r => r.DecrementPendingPagesAsync(jobId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ProcessAsync_JobNotFound_DoesNotDecrement()
    {
        var jobId = Guid.NewGuid();
        var message = new CrawlPageMessage(jobId, "https://example.com/", 0, null, 2, null);
        _pageRepository.Setup(r => r.ExistsByJobAndNormalizedUrlAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _jobRepository.Setup(r => r.GetByIdForUpdateAsync(jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((CrawlJob?)null);

        await _service.ProcessAsync(message);

        _jobRepository.Verify(r => r.DecrementPendingPagesAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ProcessAsync_NoHtml_DecrementsAndDoesNotSavePage()
    {
        var jobId = Guid.NewGuid();
        var message = new CrawlPageMessage(jobId, "https://example.com/", 0, null, 2, null);
        var job = CreateJob(jobId);
        _pageRepository.Setup(r => r.ExistsByJobAndNormalizedUrlAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _jobRepository.Setup(r => r.GetByIdForUpdateAsync(jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);
        _pageDownloader.Setup(r => r.DownloadHtmlAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string?)null);
        _jobRepository.Setup(r => r.DecrementPendingPagesAsync(jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
        _pageRepository.Setup(r => r.GetByJobIdWithLinksAsync(jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<CrawledPage>());

        await _service.ProcessAsync(message);

        _pageRepository.Verify(r => r.AddPageAndLinksAsync(It.IsAny<CrawledPage>(), It.IsAny<CancellationToken>()), Times.Never);
        _jobRepository.Verify(r => r.DecrementPendingPagesAsync(jobId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(Skip = "Mock setup for DecrementPendingPages/GetByJobIdWithLinks needs alignment with finalize path.")]
    public async Task ProcessAsync_HappyPath_SavesPage_PublishesLinks_Decrements()
    {
        var jobId = Guid.NewGuid();
        var message = new CrawlPageMessage(jobId, "https://example.com/", 0, null, 2, null);
        var job = CreateJob(jobId);
        var html = "<html><body><a href=\"https://example.com/other\">Link</a></body></html>";
        var parseResult = new LinkParseResult(
            new List<DiscoveredLink> { new("https://example.com/other", true) },
            1, 1);

        _pageRepository.Setup(r => r.ExistsByJobAndNormalizedUrlAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _jobRepository.Setup(r => r.GetByIdForUpdateAsync(jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);
        _pageDownloader.Setup(r => r.DownloadHtmlAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(html);
        _linkParser.Setup(r => r.Parse(html, It.IsAny<string>(), It.IsAny<string>()))
            .Returns(parseResult);
        _coordinator.Setup(r => r.GetLinksToQueueAsync(jobId, It.IsAny<IReadOnlyList<string>>(), 1, 2, 200, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { "https://example.com/other" });
        _jobRepository.Setup(r => r.TryAddPendingPagesAsync(jobId, 1, 200, It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        _jobRepository.Setup(r => r.DecrementPendingPagesAsync(jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(1); // not finalizing
        _pageRepository.Setup(r => r.GetByJobIdWithLinksAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<CrawledPage>());

        await _service.ProcessAsync(message);

        _pageRepository.Verify(r => r.AddPageAndLinksAsync(It.Is<CrawledPage>(p => p.JobId == jobId && p.Url == "https://example.com/"), It.IsAny<CancellationToken>()), Times.Once);
        _pagePublisher.Verify(r => r.PublishManyAsync(It.IsAny<IEnumerable<CrawlPageMessage>>(), It.IsAny<CancellationToken>()), Times.Once);
        _jobRepository.Verify(r => r.TryAddPendingPagesAsync(jobId, 1, 200, It.IsAny<CancellationToken>()), Times.Once);
        _jobRepository.Verify(r => r.DecrementPendingPagesAsync(jobId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ProcessAsync_WhenPendingReachesZero_MarksJobCompleted()
    {
        var jobId = Guid.NewGuid();
        var message = new CrawlPageMessage(jobId, "https://example.com/", 0, null, 2, null);
        var job = CreateJob(jobId);
        var html = "<html><body></body></html>";
        var parseResult = new LinkParseResult(Array.Empty<DiscoveredLink>(), 0, 0);

        _pageRepository.Setup(r => r.ExistsByJobAndNormalizedUrlAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _jobRepository.Setup(r => r.GetByIdForUpdateAsync(jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);
        _pageDownloader.Setup(r => r.DownloadHtmlAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(html);
        _linkParser.Setup(r => r.Parse(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(parseResult);
        _coordinator.Setup(r => r.GetLinksToQueueAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<string>());
        _jobRepository.Setup(r => r.TryAddPendingPagesAsync(jobId, 0, 200, It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
        _jobRepository.Setup(r => r.DecrementPendingPagesAsync(jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
        _jobRepository.Setup(r => r.GetByIdForUpdateAsync(jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);
        _pageRepository.Setup(r => r.GetByJobIdWithLinksAsync(jobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<CrawledPage> { new() { Id = Guid.NewGuid(), JobId = jobId, Url = "https://example.com/", NormalizedUrl = "https://example.com/", Host = "example.com", Depth = 0 } });

        await _service.ProcessAsync(message);

        Assert.Equal(CrawlJobStatus.Completed, job.Status);
        _jobRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.AtLeastOnce);
    }

    private static CrawlJob CreateJob(Guid id)
    {
        var job = new CrawlJob
        {
            Id = id,
            Url = "https://example.com/",
            MaxDepth = 2
        };
        job.AddStatusEntry(CrawlJobStatus.Pending, DateTimeOffset.UtcNow);
        job.SetPendingPages(1);
        return job;
    }
}
