namespace CrawlInfrastructure.Messaging;

using System.Text;
using System.Text.Json;
using CrawlDomain.Interfaces;
using CrawlDomain.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

public sealed class RabbitMqCrawlJobPublisher : ICrawlJobPublisher, IDisposable
{
    private readonly IConnection _connection;
    private readonly IModel _channel;
    private readonly string _queueName;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly ILogger<RabbitMqCrawlJobPublisher> _logger;

    public RabbitMqCrawlJobPublisher(IOptions<RabbitMqOptions> options, ILogger<RabbitMqCrawlJobPublisher> logger)
    {
        var o = options.Value;
        var factory = new ConnectionFactory
        {
            HostName = o.HostName,
            Port = o.Port,
            UserName = o.UserName,
            Password = o.Password
        };
        _connection = factory.CreateConnection();
        _channel = _connection.CreateModel();
        _queueName = o.CrawlJobQueueName;
        _channel.QueueDeclare(_queueName, durable: true, exclusive: false, autoDelete: false, arguments: null);
        _jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        _logger = logger;
    }

    public Task PublishAsync(CrawlJobMessage message, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "PublishAsync started. JobId={JobId}, ActivityId={ActivityId}, Url={Url}",
            message.JobId, message.ActivityId, message.Url);

        var json = JsonSerializer.Serialize(message, _jsonOptions);
        var body = Encoding.UTF8.GetBytes(json);
        var props = _channel.CreateBasicProperties();
        props.Persistent = true;
        props.ContentType = "application/json";
        _channel.BasicPublish(string.Empty, _queueName, props, body);

        _logger.LogInformation("PublishAsync finished. JobId={JobId}, ActivityId={ActivityId}", message.JobId, message.ActivityId);
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _channel.Dispose();
        _connection.Dispose();
    }
}
