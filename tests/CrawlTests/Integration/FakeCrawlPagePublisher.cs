namespace CrawlTests.Integration;

using CrawlDomain.Interfaces;
using CrawlDomain.Messaging;

/// <summary>No-op publisher for integration tests so RabbitMQ is not required.</summary>
public sealed class FakeCrawlPagePublisher : ICrawlPagePublisher
{
    public readonly List<CrawlPageMessage> Published = new();

    public Task PublishAsync(CrawlPageMessage message, CancellationToken cancellationToken = default)
    {
        Published.Add(message);
        return Task.CompletedTask;
    }

    public Task PublishManyAsync(IEnumerable<CrawlPageMessage> messages, CancellationToken cancellationToken = default)
    {
        Published.AddRange(messages);
        return Task.CompletedTask;
    }
}
