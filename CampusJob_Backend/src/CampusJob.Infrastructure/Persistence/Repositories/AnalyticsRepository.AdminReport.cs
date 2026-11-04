using CampusJob.Application.Features.Analytics;
using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Application.Features.Users;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed partial class AnalyticsRepository
{
    public async Task<AdminReportDto> GetAdminReportAsync(AnalyticsPeriod period, DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        var start = VietnamAnalyticsCalendar.StartUtc(period.FromDate);
        var end = VietnamAnalyticsCalendar.StartUtc(period.ToDate.AddDays(1));
        var previousStart = new DateTime(Math.Max(DateTime.MinValue.Ticks, start.Ticks - (end.Ticks - start.Ticks)), DateTimeKind.Utc);
        var users = context.Users.AsNoTracking();
        var roles = await users.GroupBy(user => user.Role.Name).OrderBy(group => group.Key)
            .Select(group => new UserRoleDistributionDto(group.Key, group.Count(),
                group.Count(user => user.AccountStatus == AccountStatus.Active && user.EmailVerifiedAtUtc != null),
                group.Count(user => user.CreatedAtUtc >= start && user.CreatedAtUtc < end)))
            .ToListAsync(cancellationToken);
        var states = await users.GroupBy(user => new { user.AccountStatus, Verified = user.EmailVerifiedAtUtc != null })
            .Select(group => new { group.Key.AccountStatus, group.Key.Verified, Count = group.Count() })
            .ToListAsync(cancellationToken);
        var statusCounts = states.GroupBy(row => UserAccountStatusRules.EffectiveStatus(row.AccountStatus, row.Verified ? nowUtc : null))
            .ToDictionary(group => group.Key, group => group.Sum(row => row.Count));
        var previousNew = await users.CountAsync(user => user.CreatedAtUtc >= previousStart && user.CreatedAtUtc < start, cancellationToken);

        var firstMonth = new DateOnly(period.ToDate.Year, period.ToDate.Month, 1);
        var growthStart = firstMonth.Year == 1 && firstMonth.Month <= 6 ? new DateOnly(1, 1, 2) : firstMonth.AddMonths(-5);
        var growthStartUtc = VietnamAnalyticsCalendar.StartUtc(growthStart);
        var growth = await users.Where(user => user.CreatedAtUtc >= growthStartUtc && user.CreatedAtUtc < end)
            .GroupBy(user => user.CreatedAtUtc.AddHours(7).Date)
            .OrderBy(group => group.Key)
            .Select(group => new { Date = group.Key, Total = group.Count(),
                Seekers = group.Count(user => user.Role.Name == "JOBSEEKER"),
                Recruiters = group.Count(user => user.Role.Name == "RECRUITER") })
            .ToListAsync(cancellationToken);
        var logs = context.SystemLogs.AsNoTracking().Where(log => log.CreatedAtUtc >= start && log.CreatedAtUtc < end);
        var activity = await logs.GroupBy(_ => 1).Select(group => new
        {
            SuccessfulLogins = group.LongCount(log => log.EventType == "LOGIN_SUCCESS" || log.EventType == "USER_LOGIN"),
            SystemErrors = group.LongCount(log => log.EventType == "SYSTEM_ERROR")
        }).SingleOrDefaultAsync(cancellationToken);
        var statusChanges = await context.ModerationActions.AsNoTracking().Where(action =>
            action.Action == ModerationActionAction.ChangeAccountStatus && action.CreatedAtUtc >= start && action.CreatedAtUtc < end)
            .GroupBy(_ => 1).Select(group => group.LongCount()).SingleOrDefaultAsync(cancellationToken);

        return new AdminReportDto
        {
            Period = period, GeneratedAtUtc = nowUtc,
            TotalUsers = roles.Sum(row => row.TotalUsers), ActiveUsers = roles.Sum(row => row.ActiveUsers),
            NewUsers = roles.Sum(row => row.NewUsers), PreviousNewUsers = previousNew,
            RoleDistribution = roles,
            StatusDistribution = Enum.GetValues<AccountStatus>().Select(status => new UserStatusCountDto(status switch
            {
                AccountStatus.PendingVerification => "PENDING_VERIFICATION", AccountStatus.Active => "ACTIVE",
                AccountStatus.Suspended => "SUSPENDED", AccountStatus.Blocked => "BLOCKED", AccountStatus.Deactivated => "DEACTIVATED",
                _ => "UNKNOWN"
            }, statusCounts.GetValueOrDefault(status))).ToList(),
            GrowthFromDate = growthStart, GrowthToDate = period.ToDate,
            Growth = growth.Select(row => new AccountGrowthDto(DateOnly.FromDateTime(row.Date), row.Total, row.Seekers, row.Recruiters)).ToList(),
            SuccessfulLogins = activity?.SuccessfulLogins ?? 0, AccountStatusChanges = statusChanges, SystemErrors = activity?.SystemErrors ?? 0
        };
    }
}
