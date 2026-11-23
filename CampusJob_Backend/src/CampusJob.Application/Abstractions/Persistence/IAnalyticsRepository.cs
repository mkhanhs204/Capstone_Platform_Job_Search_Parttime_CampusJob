using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Application.Features.Analytics.Queries.GetJobPostingPerformance;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public sealed record AnalyticsCounts(long JobsCreated, long ReportsCreated);

public interface IAnalyticsRepository
{
    Task<AdminReportDto> GetAdminReportAsync(AnalyticsPeriod period, DateTime nowUtc, CancellationToken cancellationToken = default);

    Task<AnalyticsCounts> CalculateAsync(DateTime fromUtc, DateTime toUtcExclusive,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DailyAnalyticsSnapshot>> GetSnapshotsAsync(DateOnly fromDate, DateOnly toDateExclusive,
        CancellationToken cancellationToken = default);
    Task UpsertSnapshotAsync(DailyAnalyticsSnapshot snapshot, CancellationToken cancellationToken = default);
    Task<DateOnly?> GetFirstSourceDateAsync(CancellationToken cancellationToken = default);

    Task<ManagerDashboardSnapshotDto> GetManagerSnapshotAsync(CancellationToken cancellationToken = default);
    Task<SystemAdminDashboardDto> GetSystemAdminDashboardAsync(AnalyticsPeriod period, DateTime nowUtc,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DailyActivityDto>> GetDailyActivityAsync(DateTime fromUtc, DateTime toUtcExclusive,
        DateTime nowUtc, CancellationToken cancellationToken = default);
    Task<int> GetActiveUsersAsync(string? role, CancellationToken cancellationToken = default);
    Task<int> GetActiveUsersAsync(string? role, DateTime? asOfUtc, CancellationToken cancellationToken = default) =>
        GetActiveUsersAsync(role, cancellationToken);
    Task<JobPostingPerformanceDto> GetJobPostingPerformanceAsync(GetJobPostingPerformanceQuery query,
        AnalyticsPeriod period, DateTime nowUtc, int? exportLimit = null, CancellationToken cancellationToken = default);
    Task<RecruiterDashboardDto> GetRecruiterDashboardAsync(string recruiterId, string? range = null, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();
}
