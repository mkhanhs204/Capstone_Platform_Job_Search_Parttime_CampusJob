using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Analytics.DTOs;

namespace CampusJob.Application.Features.Analytics.Queries.GetJobPostingPerformance;

public sealed class GetJobPostingPerformanceHandler(AnalyticsAccessGuard access, AnalyticsQueryValidator validator,
    IAnalyticsRepository repository, IClock clock)
{
    public Task<Result<JobPostingPerformanceDto>> HandleAsync(GetJobPostingPerformanceQuery query,
        CancellationToken cancellationToken = default) => ExecuteAsync(query, false, cancellationToken);

    public Task<Result<JobPostingPerformanceDto>> ExportAsync(GetJobPostingPerformanceQuery query,
        CancellationToken cancellationToken = default) => ExecuteAsync(query, true, cancellationToken);

    private async Task<Result<JobPostingPerformanceDto>> ExecuteAsync(GetJobPostingPerformanceQuery query, bool export,
        CancellationToken cancellationToken)
    {
        await access.RequireAccessAsync(cancellationToken: cancellationToken);
        var period = validator.Validate(query);
        var result = await repository.GetJobPostingPerformanceAsync(query, period, clock.UtcNow,
            export ? 10000 : null, cancellationToken);
        if (export && result.TotalJobs > 10000)
            throw new AppException(ErrorCode.AnalyticsExportLimitExceeded);
        return Result<JobPostingPerformanceDto>.Success(result);
    }
}
