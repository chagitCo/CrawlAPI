namespace CrawlWorker.Services;

using System.Net.Http.Headers;

public sealed class PageDownloader : IPageDownloader
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<PageDownloader> _logger;

    public PageDownloader(IHttpClientFactory httpClientFactory, ILogger<PageDownloader> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<string?> DownloadHtmlAsync(string url, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("DownloadHtmlAsync started. Url={Url}", url);
        try
        {
            using var client = _httpClientFactory.CreateClient();
            client.Timeout = Timeout;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("CrawlWorker/1.0");
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.ParseAdd("text/html");
            var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var contentType = response.Content.Headers.ContentType?.MediaType ?? "";
            if (!contentType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogInformation("DownloadHtmlAsync finished. Url={Url}, NotHtml=true", url);
                return null;
            }
            var html = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("DownloadHtmlAsync finished. Url={Url}, Length={Length}", url, html?.Length ?? 0);
            return html;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "DownloadHtmlAsync failed. Url={Url}", url);
            return null;
        }
    }
}
