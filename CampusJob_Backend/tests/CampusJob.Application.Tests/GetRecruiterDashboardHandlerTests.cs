using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Application.Features.Analytics.Queries.GetRecruiterDashboard;
using Xunit;

namespace CampusJob.Application.Tests;

public class GetRecruiterDashboardHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeAnalyticsRepository _analyticsRepository = new();

    private GetRecruiterDashboardHandler CreateHandler()
    {
        return new GetRecruiterDashboardHandler(_analyticsRepository, _currentUser);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenUserIdIsNull()
    {
        // Arrange
        _currentUser.UserId = null;
        var handler = CreateHandler();

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync());
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldReturnDashboard_WhenUserIdIsPresent()
    {
        // Arrange
        _currentUser.UserId = "recruiter_123";
        var expected = new RecruiterDashboardDto(
            OpenJobsCount: 5,
            TotalJobsCount: 10,
            PendingApplicationsCount: 3,
            OfferedApplicationsCount: 2,
            ConfirmedApplicationsCount: 4,
            CompletedApplicationsCount: 8,
            RejectedApplicationsCount: 1,
            TotalApplicationsCount: 18,
            Quota: new RecruiterDashboardQuotaDto(NormalPostsRemaining: 5, UrgentPostsRemaining: 2),
            RecentPendingCandidates: new List<RecruiterDashboardPendingCandidateDto>(),
            RecentJobs: new List<RecruiterDashboardRecentJobDto>(),
            WeeklyTrends: new List<RecruiterDashboardTrendDto>()
        );
        _analyticsRepository.DashboardToReturn = expected;

        var handler = CreateHandler();

        // Act
        var result = await handler.HandleAsync();

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(expected, result.Value);
        Assert.Equal("recruiter_123", _analyticsRepository.CapturedRecruiterId);
    }

    [Fact]
    public async Task HandleAsync_ShouldReturnAllTimeAndRangePendingCounts_AndForwardRange()
    {
        _currentUser.UserId = "recruiter_123";
        var expected = new RecruiterDashboardDto(
            OpenJobsCount: 3,
            TotalJobsCount: 7,
            PendingApplicationsCount: 11,
            OfferedApplicationsCount: 2,
            ConfirmedApplicationsCount: 3,
            CompletedApplicationsCount: 4,
            RejectedApplicationsCount: 1,
            TotalApplicationsCount: 14,
            Quota: new RecruiterDashboardQuotaDto(NormalPostsRemaining: 4, UrgentPostsRemaining: 1),
            RecentPendingCandidates: new List<RecruiterDashboardPendingCandidateDto>(),
            RecentJobs: new List<RecruiterDashboardRecentJobDto>(),
            WeeklyTrends: new List<RecruiterDashboardTrendDto>(),
            RangePendingApplicationsCount: 4
        );
        _analyticsRepository.DashboardToReturn = expected;

        var result = await CreateHandler().HandleAsync(range: "7d");

        Assert.True(result.IsSuccess);
        Assert.Equal("recruiter_123", _analyticsRepository.CapturedRecruiterId);
        Assert.Equal("7d", _analyticsRepository.CapturedRange);
        Assert.Equal(11, result.Value.PendingApplicationsCount);
        Assert.Equal(4, result.Value.RangePendingApplicationsCount);
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "recruiter_test";
        public string? Email { get; set; } = "recruiter@campusjob.test";
        public string? Role { get; set; } = "RECRUITER";
        public bool IsAuthenticated { get; set; } = true;
    }

    private sealed class FakeAnalyticsRepository : IAnalyticsRepository
    {
        public RecruiterDashboardDto? DashboardToReturn { get; set; }
        public string? CapturedRecruiterId { get; private set; }
        public string? CapturedRange { get; private set; }

        public Task<RecruiterDashboardDto> GetRecruiterDashboardAsync(string recruiterId, CancellationToken cancellationToken = default)
        {
            CapturedRecruiterId = recruiterId;
            return Task.FromResult(DashboardToReturn!);
        }

        public Task<RecruiterDashboardDto> GetRecruiterDashboardAsync(string recruiterId, string? range = null, CancellationToken cancellationToken = default)
        {
            CapturedRecruiterId = recruiterId;
            CapturedRange = range;
            return Task.FromResult(DashboardToReturn!);
        }

        public Task<AdminReportDto> GetAdminReportAsync(AnalyticsPeriod period, DateTime nowUtc, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<AnalyticsCounts> CalculateAsync(DateTime fromUtc, DateTime toUtcExclusive, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<Domain.Entities.DailyAnalyticsSnapshot>> GetSnapshotsAsync(DateOnly fromDate, DateOnly toDateExclusive, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task UpsertSnapshotAsync(Domain.Entities.DailyAnalyticsSnapshot snapshot, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<DateOnly?> GetFirstSourceDateAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<ManagerDashboardSnapshotDto> GetManagerSnapshotAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<SystemAdminDashboardDto> GetSystemAdminDashboardAsync(AnalyticsPeriod period, DateTime nowUtc, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<DailyActivityDto>> GetDailyActivityAsync(DateTime fromUtc, DateTime toUtcExclusive, DateTime nowUtc, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<int> GetActiveUsersAsync(string? role, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<JobPostingPerformanceDto> GetJobPostingPerformanceAsync(CampusJob.Application.Features.Analytics.Queries.GetJobPostingPerformance.GetJobPostingPerformanceQuery query, AnalyticsPeriod period, DateTime nowUtc, int? exportLimit = null, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }
}
