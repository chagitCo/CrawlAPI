namespace CrawlTests.Integration;

using CrawlDomain.Interfaces;
using CrawlInfrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

/// <summary>Web application factory for CrawlApi using in-memory SQLite so no PostgreSQL is required.</summary>
public sealed class CrawlApiFixture : WebApplicationFactory<Program>
{
    private const string TestConnectionString = "Data Source=:memory:;Cache=Shared";
    private bool _dbCreated;

    /// <summary>Fake publisher used when creating jobs so RabbitMQ is not required.</summary>
    public FakeCrawlPagePublisher FakePublisher { get; } = new();

    /// <summary>Ensures the in-memory database schema is created (call once per test run).</summary>
    public async Task EnsureDatabaseCreatedAsync()
    {
        if (_dbCreated) return;
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CrawlDbContext>();
        await db.Database.EnsureCreatedAsync();
        _dbCreated = true;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:CrawlDb"] = TestConnectionString
            } as IEnumerable<KeyValuePair<string, string?>>);
        });
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICrawlPagePublisher>();
            services.AddSingleton<ICrawlPagePublisher>(FakePublisher);
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        Environment.SetEnvironmentVariable("ConnectionStrings__CrawlDb", TestConnectionString);
        return base.CreateHost(builder);
    }
}
