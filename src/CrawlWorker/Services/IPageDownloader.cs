namespace CrawlWorker.Services;

public interface IPageDownloader
{
    /// <summary>Downloads the URL and returns HTML content, or null if not HTML / failed.</summary>
    Task<string?> DownloadHtmlAsync(string url, CancellationToken cancellationToken = default);
}
