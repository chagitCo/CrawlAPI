using CrawlApi.Middleware;
using CrawlApi.Services;
using CrawlInfrastructure;
using CrawlInfrastructure.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpContextAccessor();

var connectionString = builder.Configuration.GetConnectionString("CrawlDb")
    ?? throw new InvalidOperationException("Connection string 'CrawlDb' not found.");
builder.Services.AddCrawlInfrastructure(connectionString, builder.Configuration);

builder.Services.AddHealthChecks()
    .AddDbContextCheck<CrawlDbContext>("database", tags: ["ready"]);

builder.Services.AddScoped<ICrawlJobApplicationService, CrawlJobApplicationService>();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Crawl API", Version = "v1" });
});

var app = builder.Build();

app.UseMiddleware<ActivityIdMiddleware>();
app.UseMiddleware<ExceptionHandlerMiddleware>();
app.UseSwagger();
app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Crawl API v1"));
app.UseHttpsRedirection();
app.MapControllers();

app.Run();

/// <summary>Entry point for WebApplicationFactory in integration tests.</summary>
public partial class Program { }
