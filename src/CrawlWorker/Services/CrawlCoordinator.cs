namespace CrawlWorker.Services;

using CrawlDomain.Interfaces;

public sealed class CrawlCoordinator : ICrawlCoordinator
{
    private readonly ICrawledPageRepository _pageRepository;
    private readonly ILogger<CrawlCoordinator> _logger;

    public CrawlCoordinator(ICrawledPageRepository pageRepository, ILogger<CrawlCoordinator> logger)
    {
        _pageRepository = pageRepository;
        _logger = logger;
    }

    public async Task<IReadOnlyList<string>> GetLinksToQueueAsync(
        Guid jobId,
        IReadOnlyList<string> discoveredNormalizedUrls,
        int currentDepth,
        int maxDepth,
        int maxTotalPages,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("GetLinksToQueueAsync started. JobId={JobId}, DiscoveredCount={Count}, Depth={Depth}, MaxDepth={MaxDepth}",
            jobId, discoveredNormalizedUrls.Count, currentDepth, maxDepth);

        if (currentDepth >= maxDepth)
        {
            _logger.LogInformation("GetLinksToQueueAsync finished. JobId={JobId}, DepthAtMax", jobId);
            return Array.Empty<string>();
        }

        var toQueue = new List<string>();
        foreach (var url in discoveredNormalizedUrls)
        {
            var exists = await _pageRepository.ExistsByJobAndNormalizedUrlAsync(jobId, url, cancellationToken).ConfigureAwait(false);
            if (!exists)
                toQueue.Add(url);
        }

        _logger.LogInformation("GetLinksToQueueAsync finished. JobId={JobId}, ToQueueCount={Count} (after dedup/visited)", jobId, toQueue.Count);
        return toQueue;
    }
}
