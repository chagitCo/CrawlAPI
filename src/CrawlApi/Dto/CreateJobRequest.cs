namespace CrawlApi.Dto;

public sealed record CreateJobRequest(string Url, int? MaxDepth = null);
