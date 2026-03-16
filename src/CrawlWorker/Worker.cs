namespace CrawlWorker;

using CrawlDomain.Interfaces;
using CrawlDomain.Messaging;
using CrawlWorker.Services;
using Microsoft.Extensions.DependencyInjection;

public sealed class Worker : BackgroundService
{
    private const string ActivityIdKey = "ActivityId";

    private readonly ICrawlPageConsumer _consumer;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<Worker> _logger;

    public Worker(
        ICrawlPageConsumer consumer,
        IServiceScopeFactory scopeFactory,
        ILogger<Worker> logger)
    {
        _consumer = consumer;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Crawl worker starting; consuming page queue.");

        await _consumer.StartConsumingAsync(HandleMessageAsync, stoppingToken).ConfigureAwait(false);

        await Task.Delay(Timeout.Infinite, stoppingToken).ConfigureAwait(false);
    }

    private async Task HandleMessageAsync(CrawlPageMessage message, CancellationToken cancellationToken)
    {
        var activityId = message.ActivityId ?? Guid.Empty;
        using (_logger.BeginScope(new Dictionary<string, object?> { [ActivityIdKey] = activityId }))
        {
            _logger.LogInformation("HandleMessageAsync started. JobId={JobId}, ActivityId={ActivityId}, Url={Url}",
                message.JobId, activityId, message.Url);

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var crawler = scope.ServiceProvider.GetRequiredService<CrawlerService>();
                await crawler.ProcessAsync(message, cancellationToken).ConfigureAwait(false);
                _logger.LogInformation("HandleMessageAsync finished. JobId={JobId}, ActivityId={ActivityId}", message.JobId, activityId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "HandleMessageAsync failed. JobId={JobId}, ActivityId={ActivityId}, Url={Url}",
                    message.JobId, activityId, message.Url);
                throw;
            }
        }
    }
}
