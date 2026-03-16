namespace CrawlApi.Middleware;

public sealed class ActivityIdMiddleware
{
    public const string ActivityIdKey = "ActivityId";
    public const string ActivityIdHeaderName = "X-Activity-Id";

    private readonly RequestDelegate _next;
    private readonly ILogger<ActivityIdMiddleware> _logger;

    public ActivityIdMiddleware(RequestDelegate next, ILogger<ActivityIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var activityId = Guid.NewGuid();
        context.Items[ActivityIdKey] = activityId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[ActivityIdHeaderName] = activityId.ToString();
            return Task.CompletedTask;
        });

        using (_logger.BeginScope(new Dictionary<string, object?> { [ActivityIdKey] = activityId }))
        {
            await _next(context).ConfigureAwait(false);
        }
    }
}
