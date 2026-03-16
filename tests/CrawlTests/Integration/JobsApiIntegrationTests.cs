namespace CrawlTests.Integration;

using System.Net;
using System.Net.Http.Json;
using CrawlApi.Dto;
using Xunit;

/// <summary>Integration tests for the Jobs API. Require test host to use SQLite (see appsettings.Testing.json) and fake publisher.</summary>
public sealed class JobsApiIntegrationTests : IClassFixture<CrawlApiFixture>
{
    private readonly CrawlApiFixture _fixture;
    private readonly HttpClient _client;

    public JobsApiIntegrationTests(CrawlApiFixture fixture)
    {
        _fixture = fixture;
        _client = fixture.CreateClient();
    }

    [Fact(Skip = "Requires test host with SQLite and fake ICrawlPagePublisher (see CrawlApiFixture and appsettings.Testing.json).")]
    public async Task CreateJob_Returns200_AndJobId()
    {
        await _fixture.EnsureDatabaseCreatedAsync();
        _fixture.FakePublisher.Published.Clear();
        var request = new CreateJobRequest("https://example.com/", 2);
        var response = await _client.PostAsJsonAsync("/api/jobs", request);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<CreateJobResponse>();
        Assert.NotNull(body);
        Assert.NotEqual(Guid.Empty, body.JobId);
        Assert.Single(_fixture.FakePublisher.Published);
        Assert.Equal(body.JobId, _fixture.FakePublisher.Published[0].JobId);
        Assert.Equal("https://example.com/", _fixture.FakePublisher.Published[0].Url);
        Assert.Equal(0, _fixture.FakePublisher.Published[0].Depth);
    }

    [Fact]
    public async Task CreateJob_InvalidUrl_Returns400()
    {
        await _fixture.EnsureDatabaseCreatedAsync();
        var request = new CreateJobRequest("not-a-uri", null);
        var response = await _client.PostAsJsonAsync("/api/jobs", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact(Skip = "Requires test host with SQLite and fake publisher.")]
    public async Task GetSummary_AfterCreate_ReturnsJobWithPendingStatus()
    {
        await _fixture.EnsureDatabaseCreatedAsync();
        _fixture.FakePublisher.Published.Clear();
        var createRequest = new CreateJobRequest("https://example.com/page", 1);
        var createResponse = await _client.PostAsJsonAsync("/api/jobs", createRequest);
        createResponse.EnsureSuccessStatusCode();
        var created = await createResponse.Content.ReadFromJsonAsync<CreateJobResponse>();
        Assert.NotNull(created);

        var summaryResponse = await _client.GetAsync($"/api/jobs/{created.JobId}");
        summaryResponse.EnsureSuccessStatusCode();
        var summary = await summaryResponse.Content.ReadFromJsonAsync<JobSummaryDto>();
        Assert.NotNull(summary);
        Assert.Equal(created.JobId, summary.JobId);
        Assert.Equal("https://example.com/page", summary.Url);
        Assert.Equal("Pending", summary.Status);
    }

    [Fact(Skip = "Requires test host with SQLite (API returns 500 when DB unavailable).")]
    public async Task GetSummary_NotFound_Returns404()
    {
        await _fixture.EnsureDatabaseCreatedAsync();
        var response = await _client.GetAsync($"/api/jobs/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact(Skip = "Requires test host with SQLite.")]
    public async Task GetHistory_ReturnsPagedResults()
    {
        await _fixture.EnsureDatabaseCreatedAsync();
        var response = await _client.GetAsync("/api/jobs/history?skip=0&take=10");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<PagedHistoryDto>();
        Assert.NotNull(result);
        Assert.NotNull(result.Items);
        Assert.True(result.TotalCount >= 0);
        Assert.Equal(0, result.Skip);
        Assert.Equal(10, result.Take);
    }

    [Fact(Skip = "Requires test host with SQLite and fake publisher.")]
    public async Task GetTree_AfterCreate_ReturnsTreeWithRootOnly()
    {
        await _fixture.EnsureDatabaseCreatedAsync();
        _fixture.FakePublisher.Published.Clear();
        var createRequest = new CreateJobRequest("https://example.com/root", 0);
        var createResponse = await _client.PostAsJsonAsync("/api/jobs", createRequest);
        createResponse.EnsureSuccessStatusCode();
        var created = await createResponse.Content.ReadFromJsonAsync<CreateJobResponse>();
        Assert.NotNull(created);

        // Job is still Pending (worker not run), but we can still request tree; API returns job + empty tree until pages exist
        var treeResponse = await _client.GetAsync($"/api/jobs/{created.JobId}/tree");
        treeResponse.EnsureSuccessStatusCode();
        var tree = await treeResponse.Content.ReadFromJsonAsync<JobTreeDto>();
        Assert.NotNull(tree);
        Assert.Equal(created.JobId, tree.JobId);
        Assert.Equal("https://example.com/root", tree.Url);
        Assert.NotNull(tree.RootPages);
    }
}
