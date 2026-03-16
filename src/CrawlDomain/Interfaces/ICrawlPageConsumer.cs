namespace CrawlDomain.Interfaces;

using CrawlDomain.Messaging;

public interface ICrawlPageConsumer
{
    Task StartConsumingAsync(Func<CrawlPageMessage, CancellationToken, Task> handleMessageAsync, CancellationToken cancellationToken = default);
}
