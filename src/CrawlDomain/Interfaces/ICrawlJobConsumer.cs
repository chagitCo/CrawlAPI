namespace CrawlDomain.Interfaces;

using CrawlDomain.Messaging;

public interface ICrawlJobConsumer
{
    Task StartConsumingAsync(Func<CrawlJobMessage, CancellationToken, Task> handleMessageAsync, CancellationToken cancellationToken = default);
}
