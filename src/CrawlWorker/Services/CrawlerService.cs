namespace CrawlWorker.Services;

using CrawlDomain.Entities;
using CrawlDomain.Enums;
using CrawlDomain.Interfaces;
using CrawlDomain.Messaging;
using CrawlDomain.ValueObjects;

public sealed class CrawlerService
{
    private const int MaxPagesPerJob = 200;

    private readonly IPageDownloader _pageDownloader;
    private readonly ILinkParser _linkParser;
    private readonly ICrawlCoordinator _coordinator;
    private readonly ICrawlJobRepository _jobRepository;
    private readonly ICrawledPageRepository _pageRepository;
    private readonly ICrawlPagePublisher _pagePublisher;
    private readonly ILogger<CrawlerService> _logger;

    public CrawlerService(
        IPageDownloader pageDownloader,
        ILinkParser linkParser,
        ICrawlCoordinator coordinator,
        ICrawlJobRepository jobRepository,
        ICrawledPageRepository pageRepository,
        ICrawlPagePublisher pagePublisher,
        ILogger<CrawlerService> logger)
    {
        _pageDownloader = pageDownloader;
        _linkParser = linkParser;
        _coordinator = coordinator;
        _jobRepository = jobRepository;
        _pageRepository = pageRepository;
        _pagePublisher = pagePublisher;
        _logger = logger;
    }

    public async Task ProcessAsync(CrawlPageMessage message, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "ProcessAsync started. JobId={JobId}, ActivityId={ActivityId}, Url={Url}, Depth={Depth}",
            message.JobId, message.ActivityId, message.Url, message.Depth);

        if (!UrlInfo.TryCreate(message.Url, out var urlInfo) || urlInfo is null)
        {
            _logger.LogWarning("ProcessAsync invalid URL. JobId={JobId}, Url={Url}", message.JobId, message.Url);
            await DecrementAndMaybeFinalizeAsync(message.JobId, message.ActivityId, cancellationToken).ConfigureAwait(false);
            return;
        }

        var normalizedUrl = urlInfo.NormalizedUrl;

        if (await _pageRepository.ExistsByJobAndNormalizedUrlAsync(message.JobId, normalizedUrl, cancellationToken).ConfigureAwait(false))
        {
            _logger.LogInformation("ProcessAsync skipped (already crawled). JobId={JobId}, Url={Url}", message.JobId, normalizedUrl);
            await DecrementAndMaybeFinalizeAsync(message.JobId, message.ActivityId, cancellationToken).ConfigureAwait(false);
            return;
        }

        var job = await _jobRepository.GetByIdForUpdateAsync(message.JobId, cancellationToken).ConfigureAwait(false);
        if (job is null)
        {
            _logger.LogWarning("ProcessAsync job not found. JobId={JobId}", message.JobId);
            return;
        }

        if (job.Status == CrawlJobStatus.Pending)
        {
            job.MarkStarted(DateTimeOffset.UtcNow);
            await _jobRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        var html = await _pageDownloader.DownloadHtmlAsync(normalizedUrl, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(html))
        {
            _logger.LogInformation("ProcessAsync no HTML. JobId={JobId}, Url={Url}", message.JobId, normalizedUrl);
            await DecrementAndMaybeFinalizeAsync(message.JobId, message.ActivityId, cancellationToken).ConfigureAwait(false);
            return;
        }

        var startHost = UrlInfo.TryCreate(job.Url, out var startUrlInfo) && startUrlInfo is not null ? startUrlInfo.Host : urlInfo.Host;

        LinkParseResult parseResult;
        try
        {
            parseResult = _linkParser.Parse(html, normalizedUrl, startHost);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ProcessAsync parse failed. JobId={JobId}, Url={Url}", message.JobId, normalizedUrl);
            await DecrementAndMaybeFinalizeAsync(message.JobId, message.ActivityId, cancellationToken).ConfigureAwait(false);
            return;
        }

        var pageId = Guid.NewGuid();
        var page = new CrawledPage
        {
            Id = pageId,
            JobId = message.JobId,
            ParentPageId = message.ParentPageId,
            Url = normalizedUrl,
            NormalizedUrl = normalizedUrl,
            Host = urlInfo.Host,
            Depth = message.Depth
        };
        page.SetDomainLinkRatio(parseResult.InDomainCount, parseResult.TotalCount);

        foreach (var link in parseResult.Links)
        {
            page.OutgoingLinks.Add(new PageLink
            {
                Id = Guid.NewGuid(),
                SourcePageId = pageId,
                TargetUrl = link.NormalizedUrl,
                NormalizedTargetUrl = link.NormalizedUrl,
                IsWithinDomain = link.IsInDomain
            });
        }

        await _pageRepository.AddPageAndLinksAsync(page, cancellationToken).ConfigureAwait(false);

        var toQueue = await _coordinator.GetLinksToQueueAsync(
            message.JobId,
            parseResult.Links.Select(l => l.NormalizedUrl).ToList(),
            message.Depth,
            message.MaxDepth,
            MaxPagesPerJob,
            cancellationToken).ConfigureAwait(false);

        var added = await _jobRepository.TryAddPendingPagesAsync(message.JobId, toQueue.Count, MaxPagesPerJob, cancellationToken).ConfigureAwait(false);

        var messagesToPublish = toQueue.Take(added).Select(url => new CrawlPageMessage(
            message.JobId,
            url,
            message.Depth + 1,
            pageId,
            message.MaxDepth,
            message.ActivityId)).ToList();

        if (messagesToPublish.Count > 0)
            await _pagePublisher.PublishManyAsync(messagesToPublish, cancellationToken).ConfigureAwait(false);

        var newPending = await _jobRepository.DecrementPendingPagesAsync(message.JobId, cancellationToken).ConfigureAwait(false);

        if (newPending == 0)
        {
            job = await _jobRepository.GetByIdForUpdateAsync(message.JobId, cancellationToken).ConfigureAwait(false);
            if (job is not null)
            {
                job.MarkCompleted(DateTimeOffset.UtcNow);
                var processedCount = await _pageRepository.GetByJobIdWithLinksAsync(message.JobId, cancellationToken).ConfigureAwait(false)
                    ?? Array.Empty<CrawledPage>();
                job.UpdateProgress(processedCount.Count, processedCount.Count);
                await _jobRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            _logger.LogInformation("ProcessAsync finalizing job. JobId={JobId}, ActivityId={ActivityId}", message.JobId, message.ActivityId);
        }

        _logger.LogInformation("ProcessAsync finished. JobId={JobId}, Url={Url}, NewPending={NewPending}", message.JobId, normalizedUrl, newPending);
    }

    private async Task DecrementAndMaybeFinalizeAsync(Guid jobId, Guid? activityId, CancellationToken cancellationToken)
    {
        var newPending = await _jobRepository.DecrementPendingPagesAsync(jobId, cancellationToken).ConfigureAwait(false);
        if (newPending == 0)
        {
            var job = await _jobRepository.GetByIdForUpdateAsync(jobId, cancellationToken).ConfigureAwait(false);
            if (job is not null)
            {
                job.MarkCompleted(DateTimeOffset.UtcNow);
                var pages = await _pageRepository.GetByJobIdWithLinksAsync(jobId, cancellationToken).ConfigureAwait(false)
                    ?? Array.Empty<CrawledPage>();
                job.UpdateProgress(pages.Count, pages.Count);
                await _jobRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
