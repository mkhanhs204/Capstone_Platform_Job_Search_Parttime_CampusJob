namespace CampusJob.Application.Features.Analytics.DTOs;

public sealed record RecruiterDashboardDto(
    int OpenJobsCount,
    int TotalJobsCount,
    int PendingApplicationsCount,
    int OfferedApplicationsCount,
    int ConfirmedApplicationsCount,
    int CompletedApplicationsCount,
    int RejectedApplicationsCount,
    int TotalApplicationsCount,
    RecruiterDashboardQuotaDto Quota,
    IReadOnlyList<RecruiterDashboardPendingCandidateDto> RecentPendingCandidates,
    IReadOnlyList<RecruiterDashboardRecentJobDto> RecentJobs,
    IReadOnlyList<RecruiterDashboardTrendDto> WeeklyTrends,
    int RangePendingApplicationsCount = 0
);

public sealed record RecruiterDashboardQuotaDto(
    int NormalPostsRemaining,
    int UrgentPostsRemaining
);

public sealed record RecruiterDashboardPendingCandidateDto(
    long ApplicationId,
    long JobId,
    string JobTitle,
    string JobSeekerId,
    string FullName,
    string? AvatarUrl,
    DateTime AppliedAtUtc,
    string? AiScreeningStatus,
    int MatchedCriteriaCount,
    int TotalCriteriaCount
);

public sealed record RecruiterDashboardRecentJobDto(
    long Id,
    string Title,
    int Status,
    string StatusName,
    DateTime CreatedAtUtc,
    int TotalApplications,
    int ShiftsCount
);

public sealed record RecruiterDashboardTrendDto(
    string Date,
    string DayLabel,
    int Count
);
