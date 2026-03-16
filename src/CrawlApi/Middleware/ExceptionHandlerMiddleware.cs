namespace CrawlApi.Middleware;

using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

public sealed class ExceptionHandlerMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlerMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    public ExceptionHandlerMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlerMiddleware> logger,
        IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex).ConfigureAwait(false);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception ex)
    {
        var activityId = context.Items[ActivityIdMiddleware.ActivityIdKey] as Guid?;

        var (statusCode, title, includeDetail) = MapExceptionToResponse(ex, _environment);
        var detail = includeDetail ? ex.Message : null;
        if (statusCode == HttpStatusCode.InternalServerError)
        {
            _logger.LogError(ex, "Unhandled exception. ActivityId={ActivityId}, Path={Path}",
                activityId, context.Request.Path);
        }
        else
        {
            _logger.LogWarning(ex, "Request error. ActivityId={ActivityId}, StatusCode={StatusCode}, Path={Path}",
                activityId, (int)statusCode, context.Request.Path);
        }

        context.Response.StatusCode = (int)statusCode;
        context.Response.ContentType = "application/json";

        var problem = new ProblemDetails
        {
            Type = "https://tools.ietf.org/html/rfc7231#section-6.5.1",
            Title = title,
            Status = (int)statusCode,
            Detail = detail,
            Instance = context.Request.Path
        };
        problem.Extensions["activityId"] = activityId?.ToString() ?? string.Empty;

        await context.Response.WriteAsync(JsonSerializer.Serialize(problem, JsonOptions)).ConfigureAwait(false);
    }

    private static (HttpStatusCode statusCode, string title, bool includeDetail) MapExceptionToResponse(Exception ex, IHostEnvironment environment)
    {
        return ex switch
        {
            ArgumentOutOfRangeException => (HttpStatusCode.BadRequest, "Bad request", true),
            ArgumentException => (HttpStatusCode.BadRequest, "Bad request", true),
            KeyNotFoundException => (HttpStatusCode.NotFound, "Not found", true),
            InvalidOperationException => (HttpStatusCode.BadRequest, "Invalid operation", environment.IsDevelopment()),
            OperationCanceledException => (HttpStatusCode.BadRequest, "Request cancelled", false),
            _ => (HttpStatusCode.InternalServerError, "An error occurred", environment.IsDevelopment())
        };
    }
}
