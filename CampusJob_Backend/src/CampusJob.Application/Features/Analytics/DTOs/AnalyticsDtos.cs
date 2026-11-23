using CampusJob.Application.Common.Models;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Analytics.DTOs;

public sealed record AnalyticsPeriod(DateOnly FromDate, DateOnly ToDate)
{
    public DateTime StartUtc => FromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
    public DateTime EndUtcExclusive => ToDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
}

/// <summary>Daily event cohorts. Application outcomes are their status at aggregation time.</summary>
public sealed class DailyActivityDto
{
    public DateOnly Date { get; set; }
    public DateTime AggregatedAtUtc { get; set; }
    public int NewJobSeekers { get; set; }
    public int NewRecruiters { get; set; }
    public int JobsPosted { get; set; }
    public int Applications { get; set; }
    public int CompletedApplications { get; set; }
    public int ReportsCreated { get; set; }
    public int JobReports { get; set; }
    public int PostReports { get; set; }
    public int CommentReports { get; set; }
    public int UserReports { get; set; }
    public int ApplicationReports { get; set; }
    public int ReviewReports { get; set; }
    public int Transactions { get; set; }
    public int PaidTransactions { get; set; }
    public decimal Revenue { get; set; }
}

public sealed record ActivityTrendDto(DateOnly Date, int NewUsers, int JobsPosted,
    int Applications, int CompletedApplications, int ReportsCreated, int Transactions, decimal Revenue);

public sealed record ReportDistributionDto(string TargetType, int Count);

public sealed class OperationalStatisticsDto
{
    public AnalyticsPeriod Period { get; init; } = null!;
    public DateTime GeneratedAtUtc { get; init; }
    public DateTime? HistoricalDataAsOfUtc { get; init; }
    public string? Role { get; init; }
    public int ActiveUsers { get; init; }
    public int PreviousActiveUsers { get; init; }
    public int NewUsers { get; init; }
    public int JobsPosted { get; init; }
    public int Applications { get; init; }
    public int CompletedApplications { get; init; }
    public decimal CompletionRate => AnalyticsRates.Percent(CompletedApplications, Applications);
    public int ReportsCreated { get; init; }
    public int Transactions { get; init; }
    public int PaidTransactions { get; init; }
    public decimal Revenue { get; init; }
    public IReadOnlyList<ActivityTrendDto> Activity { get; init; } = [];
    public IReadOnlyList<ActivityTrendDto> WeeklyActivity => Activity.GroupBy(row =>
        row.Date.AddDays(-((int)row.Date.DayOfWeek + 6) % 7)).Select(group => new ActivityTrendDto(group.Key,
            group.Sum(row => row.NewUsers), group.Sum(row => row.JobsPosted), group.Sum(row => row.Applications),
            group.Sum(row => row.CompletedApplications), group.Sum(row => row.ReportsCreated),
            group.Sum(row => row.Transactions), group.Sum(row => row.Revenue))).ToList();
    public IReadOnlyList<ReportDistributionDto> ReportDistribution { get; init; } = [];
}

public sealed record PendingJobDto(long Id, string Title, string RecruiterId, DateTime CreatedAtUtc);
public sealed record RecentReportDto(long Id, string TargetType, string TargetId, string Reason,
    string Status, DateTime CreatedAtUtc);

public sealed class ManagerDashboardSnapshotDto
{
    public int PendingModerationJobs { get; init; }
    public int UnresolvedReports { get; init; }
    public int UsersPendingVerification { get; init; }
    public int UnverifiedRecruiters { get; init; }
    public IReadOnlyList<PendingJobDto> PendingJobs { get; init; } = [];
    public IReadOnlyList<RecentReportDto> RecentReports { get; init; } = [];
}

public sealed record ManagerDashboardDto(AnalyticsPeriod Period, DateTime GeneratedAtUtc,
    ManagerDashboardSnapshotDto Attention, OperationalStatisticsDto Statistics);

public sealed record UserRoleDistributionDto(string Role, int TotalUsers, int ActiveUsers, int NewUsers);
public sealed record AccountGrowthDto(DateOnly Date, int NewUsers, int NewJobSeekers = 0, int NewRecruiters = 0);
public sealed record ActiveUserTrendDto(DateOnly Date, int ActiveUsers);
public sealed record SystemActivityDto(long Id, string? ActorUserId, string EventType, DateTime CreatedAtUtc,
    string? ActorDisplayName = null, string? Message = null);
public sealed record LatestBackupDto(long Id, string BackupName, string Status, DateTime CreatedAtUtc);

public sealed class SystemAdminDashboardDto
{
    public AnalyticsPeriod Period { get; init; } = null!;
    public DateTime GeneratedAtUtc { get; init; }
    public int TotalUsers { get; init; }
    public int ActiveUsers { get; init; }
    public int NewUsers { get; init; }
    public int PreviousNewUsers { get; init; }
    public IReadOnlyList<UserRoleDistributionDto> RoleDistribution { get; init; } = [];
    public IReadOnlyList<AccountGrowthDto> AccountGrowth { get; init; } = [];
    public IReadOnlyList<ActiveUserTrendDto> ActiveUserTrend { get; init; } = [];
    public IReadOnlyList<SystemActivityDto> RecentActivities { get; init; } = [];
    public LatestBackupDto? LatestBackup { get; init; }
}

public enum JobPerformanceSort { Applications, Hired, Newest }

public sealed class JobPostingPerformanceItemDto
{
    public long JobId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string RecruiterId { get; init; } = string.Empty;
    public string CompanyName { get; init; } = string.Empty;
    public int CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public JobStatus Status { get; init; }
    public bool IsHidden { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public DateTime? ExpiredAtUtc { get; init; }
    public int Vacancies { get; init; }
    public int Applications { get; init; }
    public int SelectedApplications { get; init; }
    public int HiredApplications { get; init; }
    public int CompletedApplications { get; init; }
    public int? Views => null;
    public decimal? ViewToApplicationRate => null;
    public decimal HiringRate => AnalyticsRates.Percent(HiredApplications, Applications);
}

public sealed record JobApplicationTrendDto(DateOnly Date, int Applications, int HiredApplications)
{
    public int? Views => null;
}

public sealed class JobPostingPerformanceDto
{
    public AnalyticsPeriod Period { get; init; } = null!;
    public DateTime GeneratedAtUtc { get; init; }
    public bool ViewTrackingAvailable => false;
    public int? Views => null;
    public decimal? ViewToApplicationRate => null;
    public int TotalJobs { get; init; }
    public int ExpiredJobs { get; init; }
    public int Applications { get; init; }
    public int SelectedApplications { get; init; }
    public int HiredApplications { get; init; }
    public int CompletedApplications { get; init; }
    public decimal HiringRate => AnalyticsRates.Percent(HiredApplications, Applications);
    public IReadOnlyList<JobApplicationTrendDto> Activity { get; init; } = [];
    public IReadOnlyList<JobApplicationTrendDto> WeeklyActivity => Activity.GroupBy(row =>
        row.Date.AddDays(-((int)row.Date.DayOfWeek + 6) % 7)).Select(group => new JobApplicationTrendDto(group.Key,
            group.Sum(row => row.Applications), group.Sum(row => row.HiredApplications))).ToList();
    public PaginatedResult<JobPostingPerformanceItemDto> Jobs { get; init; } = new([], 0, 1, 20);
}

public static class AnalyticsRates
{
    public static decimal Percent(int numerator, int denominator) =>
        denominator == 0 ? 0 : Math.Round(100m * numerator / denominator, 2);
}
