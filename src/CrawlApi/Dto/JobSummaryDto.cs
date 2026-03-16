namespace CrawlApi.Dto;

public sealed record JobSummaryDto(
    Guid JobId,
    string Url,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    string? FailureReason,
    int TotalPages,
    int ProcessedPages);
