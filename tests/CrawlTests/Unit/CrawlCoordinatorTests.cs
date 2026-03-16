namespace CrawlTests.Unit;

using CrawlDomain.Interfaces;
using CrawlWorker.Services;
using Moq;

public sealed class CrawlCoordinatorTests
{
    private readonly Mock<ICrawledPageRepository> _pageRepo = new();
    private readonly CrawlCoordinator _coordinator;

    public CrawlCoordinatorTests()
    {
        _coordinator = new CrawlCoordinator(_pageRepo.Object, Microsoft.Extensions.Logging.Abstractions.NullLogger<CrawlCoordinator>.Instance);
    }

    [Fact]
    public async Task GetLinksToQueueAsync_WhenDepthAtMax_ReturnsEmpty()
    {
        var result = await _coordinator.GetLinksToQueueAsync(
            Guid.NewGuid(),
            ["https://example.com/page"],
            currentDepth: 2,
            maxDepth: 2,
            maxTotalPages: 200);
        Assert.Empty(result);
        _pageRepo.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetLinksToQueueAsync_FiltersAlreadyCrawled()
    {
        var jobId = Guid.NewGuid();
        _pageRepo
            .Setup(r => r.ExistsByJobAndNormalizedUrlAsync(jobId, "https://example.com/a", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _pageRepo
            .Setup(r => r.ExistsByJobAndNormalizedUrlAsync(jobId, "https://example.com/b", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var urls = new[] { "https://example.com/a", "https://example.com/b" };
        var result = await _coordinator.GetLinksToQueueAsync(jobId, urls, 0, 2, 200);

        Assert.Single(result);
        Assert.Equal("https://example.com/b", result[0]);
    }

    [Fact]
    public async Task GetLinksToQueueAsync_ReturnsAll_WhenNoneCrawled()
    {
        var jobId = Guid.NewGuid();
        _pageRepo
            .Setup(r => r.ExistsByJobAndNormalizedUrlAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var urls = new[] { "https://example.com/1", "https://example.com/2" };
        var result = await _coordinator.GetLinksToQueueAsync(jobId, urls, 0, 2, 200);

        Assert.Equal(2, result.Count);
        Assert.Contains("https://example.com/1", result);
        Assert.Contains("https://example.com/2", result);
    }
}
