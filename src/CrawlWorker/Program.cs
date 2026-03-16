using CrawlInfrastructure;
using CrawlWorker;
using CrawlWorker.Services;

var builder = Host.CreateApplicationBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("CrawlDb")
    ?? throw new InvalidOperationException("Connection string 'CrawlDb' not found.");
builder.Services.AddCrawlInfrastructure(connectionString, builder.Configuration);

builder.Services.AddHttpClient();
builder.Services.AddScoped<IPageDownloader, PageDownloader>();
builder.Services.AddScoped<ILinkParser, LinkParser>();
builder.Services.AddScoped<ICrawlCoordinator, CrawlCoordinator>();
builder.Services.AddScoped<CrawlerService>();
builder.Services.AddHostedService<Worker>();

var host = builder.Build();
await host.RunAsync();
