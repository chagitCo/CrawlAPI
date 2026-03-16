namespace CrawlApi.Controllers;

using CrawlApi.Dto;
using CrawlApi.Services;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class JobsController : ControllerBase
{
    private readonly ICrawlJobApplicationService _jobService;
    private readonly ILogger<JobsController> _logger;

    public JobsController(ICrawlJobApplicationService jobService, ILogger<JobsController> logger)
    {
        _jobService = jobService;
        _logger = logger;
    }

    /// <summary>Create a new crawl job.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(CreateJobResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CreateJobResponse>> Create([FromBody] CreateJobRequest request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Jobs Create started. Url={Url}", request.Url);
        var response = await _jobService.CreateJobAsync(request, cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Jobs Create finished. JobId={JobId}", response.JobId);
        return Ok(response);
    }

    /// <summary>Get job status and summary.</summary>
    [HttpGet("{jobId:guid}")]
    [ProducesResponseType(typeof(JobSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JobSummaryDto>> GetSummary(Guid jobId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Jobs GetSummary started. JobId={JobId}", jobId);
        var summary = await _jobService.GetJobSummaryAsync(jobId, cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Jobs GetSummary finished. JobId={JobId}, Found={Found}", jobId, summary is not null);
        return summary is null ? NotFound() : Ok(summary);
    }

    /// <summary>Get hierarchical tree result for a completed job.</summary>
    [HttpGet("{jobId:guid}/tree")]
    [ProducesResponseType(typeof(JobTreeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JobTreeDto>> GetTree(Guid jobId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Jobs GetTree started. JobId={JobId}", jobId);
        var tree = await _jobService.GetJobTreeAsync(jobId, cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Jobs GetTree finished. JobId={JobId}, Found={Found}", jobId, tree is not null);
        return tree is null ? NotFound() : Ok(tree);
    }

    /// <summary>List job history, most recent first (paginated).</summary>
    [HttpGet("history")]
    [ProducesResponseType(typeof(PagedHistoryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedHistoryDto>> GetHistory(
        [FromQuery] int skip = 0,
        [FromQuery] int take = 20,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Jobs GetHistory started. Skip={Skip}, Take={Take}", skip, take);
        if (skip < 0) skip = 0;
        var result = await _jobService.GetHistoryAsync(skip, take, cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Jobs GetHistory finished. ReturnedCount={Count}", result.Items.Count);
        return Ok(result);
    }
}
