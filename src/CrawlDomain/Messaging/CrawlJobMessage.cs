namespace CrawlDomain.Messaging;

public sealed record CrawlJobMessage(Guid JobId, string Url, int MaxDepth, Guid? ActivityId = null);
