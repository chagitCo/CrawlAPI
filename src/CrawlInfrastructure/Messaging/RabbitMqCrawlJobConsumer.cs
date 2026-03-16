namespace CrawlInfrastructure.Messaging;

using System.Text;
using System.Text.Json;
using CrawlDomain.Interfaces;
using CrawlDomain.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

public sealed class RabbitMqCrawlJobConsumer : ICrawlJobConsumer, IDisposable
{
    private readonly IConnection _connection;
    private readonly IModel _channel;
    private readonly string _queueName;
    private readonly string _dlqName;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly ILogger<RabbitMqCrawlJobConsumer> _logger;

    public RabbitMqCrawlJobConsumer(IOptions<RabbitMqOptions> options, ILogger<RabbitMqCrawlJobConsumer> logger)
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
        _dlqName = o.CrawlJobDlqName;
        _channel.QueueDeclare(_queueName, durable: true, exclusive: false, autoDelete: false, arguments: null);
        _channel.QueueDeclare(_dlqName, durable: true, exclusive: false, autoDelete: false, arguments: null);
        _jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        _logger = logger;
    }

    public Task StartConsumingAsync(Func<CrawlJobMessage, CancellationToken, Task> handleMessageAsync, CancellationToken cancellationToken = default)
    {
        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.Received += async (_, ea) =>
        {
            CrawlJobMessage? message = null;
            try
            {
                var body = ea.Body.ToArray();
                var json = Encoding.UTF8.GetString(body);
                message = JsonSerializer.Deserialize<CrawlJobMessage>(json, _jsonOptions);
                if (message is null)
                {
                    _logger.LogWarning("Received invalid or null message, sending to DLQ");
                    PublishToDlq(ea.Body.ToArray(), "Invalid JSON or null message");
                    _channel.BasicAck(ea.DeliveryTag, false);
                    return;
                }

                _logger.LogInformation(
                    "Consume message started. JobId={JobId}, ActivityId={ActivityId}, Url={Url}",
                    message.JobId, message.ActivityId, message.Url);

                await handleMessageAsync(message, cancellationToken).ConfigureAwait(false);

                _logger.LogInformation("Consume message finished. JobId={JobId}, ActivityId={ActivityId}", message.JobId, message.ActivityId);
                _channel.BasicAck(ea.DeliveryTag, false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Consume message failed. JobId={JobId}, ActivityId={ActivityId}", message?.JobId, message?.ActivityId);
                PublishToDlq(ea.Body.ToArray(), "Processing failed");
                _channel.BasicNack(ea.DeliveryTag, false, false);
            }
        };
        _channel.BasicConsume(_queueName, autoAck: false, consumer);
        return Task.CompletedTask;
    }

    private void PublishToDlq(byte[] body, string reason)
    {
        var props = _channel.CreateBasicProperties();
        props.Persistent = true;
        props.ContentType = "application/json";
        props.Headers = new Dictionary<string, object?> { ["x-dlq-reason"] = reason };
        _channel.BasicPublish(string.Empty, _dlqName, props, body);
    }

    public void Dispose()
    {
        _channel.Dispose();
        _connection.Dispose();
    }
}
