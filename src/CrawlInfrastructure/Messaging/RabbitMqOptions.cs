namespace CrawlInfrastructure.Messaging;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string HostName { get; set; } = "localhost";

    public int Port { get; set; } = 5672;

    public string UserName { get; set; } = "guest";

    public string Password { get; set; } = "guest";

    public string CrawlJobQueueName { get; set; } = "crawl.jobs";

    public string CrawlJobDlqName { get; set; } = "crawl.jobs.dlq";
}
