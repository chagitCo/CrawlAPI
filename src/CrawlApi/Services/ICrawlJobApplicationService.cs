namespace CrawlApi.Services;

using CrawlApi.Dto;

public interface ICrawlJobApplicationService
{
    Task<CreateJobResponse> CreateJobAsync(CreateJobRequest request, CancellationToken cancellationToken = default);

    Task<JobSummaryDto?> GetJobSummaryAsync(Guid jobId, CancellationToken cancellationToken = default);

    Task<JobTreeDto?> GetJobTreeAsync(Guid jobId, CancellationToken cancellationToken = default);

    Task<PagedHistoryDto> GetHistoryAsync(int skip, int take, CancellationToken cancellationToken = default);
}
