namespace CrawlApi.Services;

using CrawlApi.Dto;
using CrawlApi.Middleware;
using CrawlDomain.Entities;
using CrawlDomain.Enums;
using CrawlDomain.Interfaces;
using CrawlDomain.Messaging;
using CrawlDomain.ValueObjects;
using Microsoft.AspNetCore.Http;

public sealed class CrawlJobApplicationService : ICrawlJobApplicationService
{
    private const int DefaultMaxDepth = 2;
    private const int MaxHistoryPageSize = 100;

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ICrawlJobRepository _jobRepository;
    private readonly ICrawledPageRepository _pageRepository;
    private readonly ICrawlPagePublisher _pagePublisher;
    private readonly ILogger<CrawlJobApplicationService> _logger;

    public CrawlJobApplicationService(
        IHttpContextAccessor httpContextAccessor,
        ICrawlJobRepository jobRepository,
        ICrawledPageRepository pageRepository,
        ICrawlPagePublisher pagePublisher,
        ILogger<CrawlJobApplicationService> logger)
    {
        _httpContextAccessor = httpContextAccessor;
        _jobRepository = jobRepository;
        _pageRepository = pageRepository;
        _pagePublisher = pagePublisher;
        _logger = logger;
    }

    public async Task<CreateJobResponse> CreateJobAsync(CreateJobRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("CreateJobAsync started. Url={Url}, MaxDepth={MaxDepth}", request.Url, request.MaxDepth);

        var activityId = _httpContextAccessor.HttpContext?.Items[ActivityIdMiddleware.ActivityIdKey] as Guid?;

        var (urlInfo, maxDepth) = ValidateAndParseCreateJobRequest(request);
        _logger.LogInformation("CreateJobAsync validation passed. NormalizedUrl={NormalizedUrl}, MaxDepth={MaxDepth}", urlInfo.NormalizedUrl, maxDepth);

        var job = await CreateAndPersistJobAsync(urlInfo, maxDepth, cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("CreateJobAsync job persisted. JobId={JobId}, enqueueing for crawl", job.Id);

        await EnqueueJobForCrawlingAsync(job, activityId, cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("CreateJobAsync finished. JobId={JobId}", job.Id);
        return new CreateJobResponse(job.Id);
    }

    public async Task<JobSummaryDto?> GetJobSummaryAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("GetJobSummaryAsync started. JobId={JobId}", jobId);

        var job = await _jobRepository.GetByIdAsync(jobId, cancellationToken).ConfigureAwait(false);
        if (job is null)
        {
            _logger.LogInformation("GetJobSummaryAsync job not found. JobId={JobId}", jobId);
            return null;
        }

        var result = MapToSummary(job);
        _logger.LogInformation("GetJobSummaryAsync finished. JobId={JobId}, Status={Status}", jobId, result.Status);
        return result;
    }

    public async Task<JobTreeDto?> GetJobTreeAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("GetJobTreeAsync started. JobId={JobId}", jobId);

        var job = await _jobRepository.GetByIdAsync(jobId, cancellationToken).ConfigureAwait(false);
        if (job is null)
        {
            _logger.LogInformation("GetJobTreeAsync job not found. JobId={JobId}", jobId);
            return null;
        }

        var pages = await _pageRepository.GetByJobIdWithLinksAsync(jobId, cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("GetJobTreeAsync loaded pages. JobId={JobId}, PageCount={PageCount}", jobId, pages.Count);

        var rootPages = BuildTree(pages, parentId: null);
        var result = new JobTreeDto(
            job.Id,
            job.Url,
            job.Status.ToString(),
            rootPages.Select(p => MapToPageNode(p, pages)).ToList());

        _logger.LogInformation("GetJobTreeAsync finished. JobId={JobId}, PageCount={PageCount}, RootCount={RootCount}", jobId, pages.Count, rootPages.Count);
        return result;
    }

    public async Task<PagedHistoryDto> GetHistoryAsync(int skip, int take, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("GetHistoryAsync started. Skip={Skip}, Take={Take}", skip, take);

        take = Math.Clamp(take, 1, MaxHistoryPageSize);
        var jobs = await _jobRepository.GetHistoryOrderedByCreatedDescAsync(skip, take, cancellationToken).ConfigureAwait(false);
        var totalCount = await _jobRepository.GetHistoryCountAsync(cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("GetHistoryAsync loaded. ReturnedCount={Count}, TotalCount={TotalCount}", jobs.Count, totalCount);

        var result = new PagedHistoryDto(
            jobs.Select(j => new JobHistoryDto(j.Id, j.Url, j.Status.ToString(), j.CreatedAt, j.CompletedAt)).ToList(),
            totalCount,
            skip,
            take);

        _logger.LogInformation("GetHistoryAsync finished. Skip={Skip}, Take={Take}, ReturnedCount={Count}", skip, take, result.Items.Count);
        return result;
    }

    private async Task<CrawlJob> CreateAndPersistJobAsync(UrlInfo urlInfo, int maxDepth, CancellationToken cancellationToken)
    {
        var job = new CrawlJob
        {
            Id = Guid.NewGuid(),
            Url = urlInfo.NormalizedUrl,
            MaxDepth = maxDepth
        };
        job.AddStatusEntry(CrawlJobStatus.Pending, job.CreatedAt);
        job.SetPendingPages(1);

        _logger.LogInformation("CreateAndPersistJobAsync creating job. JobId={JobId}, Url={Url}", job.Id, job.Url);

        await _jobRepository.AddAsync(job, cancellationToken).ConfigureAwait(false);
        return job;
    }

    private Task EnqueueJobForCrawlingAsync(CrawlJob job, Guid? activityId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("EnqueueJobForCrawlingAsync publishing initial page. JobId={JobId}, ActivityId={ActivityId}", job.Id, activityId);
        var message = new CrawlPageMessage(job.Id, job.Url, Depth: 0, ParentPageId: null, job.MaxDepth, activityId);
        return _pagePublisher.PublishAsync(message, cancellationToken);
    }

    private static (UrlInfo urlInfo, int maxDepth) ValidateAndParseCreateJobRequest(CreateJobRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Url))
        {
            throw new ArgumentException("URL is required.", nameof(request));
        }

        if (!UrlInfo.TryCreate(request.Url, out var urlInfo) || urlInfo is null)
        {
            throw new ArgumentException("Invalid or unsupported URL. Only http and https are allowed.", nameof(request));
        }

        var maxDepth = request.MaxDepth ?? DefaultMaxDepth;
        if (maxDepth < 0 || maxDepth > 10)
        {
            throw new ArgumentOutOfRangeException(nameof(request), "MaxDepth must be between 0 and 10.");
        }

        return (urlInfo, maxDepth);
    }

    private static JobSummaryDto MapToSummary(CrawlJob job) =>
        new(
            job.Id,
            job.Url,
            job.Status.ToString(),
            job.CreatedAt,
            job.StartedAt,
            job.CompletedAt,
            job.FailureReason,
            job.TotalPages,
            job.ProcessedPages);

    private static IReadOnlyList<CrawledPage> BuildTree(IReadOnlyList<CrawledPage> pages, Guid? parentId)
    {
        return pages.Where(p => p.ParentPageId == parentId).ToList();
    }

    private static PageNodeDto MapToPageNode(CrawledPage page, IReadOnlyList<CrawledPage> allPages)
    {
        var children = BuildTree(allPages, page.Id);
        return new PageNodeDto(
            page.Id,
            page.Url,
            page.NormalizedUrl,
            page.Depth,
            page.DomainLinkRatio,
            children.Select(c => MapToPageNode(c, allPages)).ToList());
    }
}
