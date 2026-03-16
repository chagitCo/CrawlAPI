namespace CrawlInfrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using CrawlDomain.Interfaces;
using CrawlInfrastructure.Data;
using CrawlInfrastructure.Messaging;
using CrawlInfrastructure.Repositories;

public static class DependencyInjection
{
    public static IServiceCollection AddCrawlInfrastructure(this IServiceCollection services, string connectionString, IConfiguration? configuration = null)
    {
        services.AddDbContext<CrawlDbContext>(options =>
        {
            if (connectionString.Contains("Data Source=", StringComparison.OrdinalIgnoreCase))
                options.UseSqlite(connectionString);
            else
                options.UseNpgsql(connectionString);
        });

        services.AddScoped<ICrawlJobRepository, CrawlJobRepository>();
        services.AddScoped<ICrawledPageRepository, CrawledPageRepository>();
        services.AddScoped<IPageLinkRepository, PageLinkRepository>();

        if (configuration is not null)
        {
            services.Configure<RabbitMqOptions>(options =>
            {
                configuration.GetSection(RabbitMqOptions.SectionName).Bind(options);
            });
        }

        services.AddSingleton<ICrawlJobPublisher, RabbitMqCrawlJobPublisher>();
        services.AddSingleton<ICrawlJobConsumer, RabbitMqCrawlJobConsumer>();
        services.AddSingleton<ICrawlPagePublisher, RabbitMqCrawlPagePublisher>();
        services.AddSingleton<ICrawlPageConsumer, RabbitMqCrawlPageConsumer>();

        return services;
    }
}
