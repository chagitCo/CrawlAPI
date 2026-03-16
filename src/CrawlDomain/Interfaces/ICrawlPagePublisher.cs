namespace CrawlDomain.Interfaces;

using CrawlDomain.Messaging;

public interface ICrawlPagePublisher
{
    Task PublishAsync(CrawlPageMessage message, CancellationToken cancellationToken = default);

    Task PublishManyAsync(IEnumerable<CrawlPageMessage> messages, CancellationToken cancellationToken = default);
}
