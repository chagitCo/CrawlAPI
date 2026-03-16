namespace CrawlApi.Dto;

public sealed record JobTreeDto(Guid JobId, string Url, string Status, IReadOnlyList<PageNodeDto> RootPages);

public sealed record PageNodeDto(
    Guid PageId,
    string Url,
    string NormalizedUrl,
    int Depth,
    decimal DomainLinkRatio,
    IReadOnlyList<PageNodeDto> Children);
