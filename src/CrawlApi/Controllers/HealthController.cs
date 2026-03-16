namespace CrawlApi.Controllers;

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class HealthController : ControllerBase
{
    private readonly HealthCheckService _healthCheckService;
    private readonly ILogger<HealthController> _logger;

    public HealthController(HealthCheckService healthCheckService, ILogger<HealthController> logger)
    {
        _healthCheckService = healthCheckService;
        _logger = logger;
    }

    /// <summary>Returns the health status of the API and its dependencies.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(HealthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HealthResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<HealthResponse>> Get(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Health Get started.");
        var report = await _healthCheckService.CheckHealthAsync(cancellationToken).ConfigureAwait(false);
        var response = new HealthResponse(
            report.Status == HealthStatus.Healthy ? "Healthy" : "Unhealthy",
            DateTimeOffset.UtcNow,
            report.Entries.ToDictionary(
                e => e.Key,
                e => new HealthEntryDto(
                    e.Value.Status.ToString(),
                    e.Value.Description,
                    e.Value.Duration.TotalMilliseconds)));

        _logger.LogInformation("Health Get finished. Status={Status}", response.Status);
        return report.Status == HealthStatus.Healthy
            ? Ok(response)
            : StatusCode(StatusCodes.Status503ServiceUnavailable, response);
    }
}

public sealed record HealthResponse(
    string Status,
    DateTimeOffset Timestamp,
    IReadOnlyDictionary<string, HealthEntryDto> Entries);

public sealed record HealthEntryDto(string Status, string? Description, double DurationMilliseconds);
