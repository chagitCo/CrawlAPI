namespace CrawlDomain.Interfaces;

using CrawlDomain.Messaging;

public interface ICrawlJobPublisher
{
    Task PublishAsync(CrawlJobMessage message, CancellationToken cancellationToken = default);
}
