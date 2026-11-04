namespace CampusJob.Application.Features.Analytics.DTOs;

public sealed record UserStatusCountDto(string Status, int Count);

public sealed class AdminReportDto
{
    public AnalyticsPeriod Period { get; init; } = null!;
    public DateTime GeneratedAtUtc { get; init; }
    public string TimeZone => "Asia/Ho_Chi_Minh";
    public int TotalUsers { get; init; }
    public int ActiveUsers { get; init; }
    public int NewUsers { get; init; }
    public int PreviousNewUsers { get; init; }
    public IReadOnlyList<UserRoleDistributionDto> RoleDistribution { get; init; } = [];
    public IReadOnlyList<UserStatusCountDto> StatusDistribution { get; init; } = [];
    public DateOnly GrowthFromDate { get; init; }
    public DateOnly GrowthToDate { get; init; }
    public IReadOnlyList<AccountGrowthDto> Growth { get; init; } = [];
    public long SuccessfulLogins { get; init; }
    public long AccountStatusChanges { get; init; }
    public long SystemErrors { get; init; }
}
