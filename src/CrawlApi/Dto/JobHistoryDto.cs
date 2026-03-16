namespace CrawlApi.Dto;

public sealed record JobHistoryDto(
    Guid JobId,
    string Url,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);

public sealed record PagedHistoryDto(IReadOnlyList<JobHistoryDto> Items, int TotalCount, int Skip, int Take);
