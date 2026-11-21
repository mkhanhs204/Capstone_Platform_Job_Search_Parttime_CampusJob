using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Application.Features.Analytics.Queries.GetJobPostingPerformance;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed partial class AnalyticsRepository(CampusJobDbContext context) : IAnalyticsRepository
{
    public async Task<ManagerDashboardSnapshotDto> GetManagerSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var pendingJobs = context.Jobs.AsNoTracking()
            .Where(job => job.ManagerModerationStatus == JobManagerModerationStatus.Pending);
        var reports = context.Reports.AsNoTracking();
        var recent = await reports.OrderByDescending(report => report.CreatedAtUtc).ThenByDescending(report => report.Id)
            .Take(10).Select(report => new { report.Id, report.TargetType, report.TargetId, report.Reason, report.Status, report.CreatedAtUtc })
            .ToListAsync(cancellationToken);
        return new()
        {
            PendingModerationJobs = await pendingJobs.CountAsync(cancellationToken),
            UnresolvedReports = await reports.CountAsync(report => report.Status == ReportStatus.Pending ||
                report.Status == ReportStatus.InReview || report.Status == ReportStatus.Accepted, cancellationToken),
            UsersPendingVerification = await context.Users.AsNoTracking().CountAsync(user =>
                (user.Role.Name == "JOBSEEKER" || user.Role.Name == "RECRUITER") &&
                (user.AccountStatus == AccountStatus.PendingVerification ||
                    (user.AccountStatus == AccountStatus.Active && user.EmailVerifiedAtUtc == null)), cancellationToken),
            UnverifiedRecruiters = await context.Recruiters.AsNoTracking()
                .CountAsync(recruiter => !recruiter.IsVerified, cancellationToken),
            PendingJobs = await pendingJobs.OrderBy(job => job.CreatedAtUtc).ThenBy(job => job.Id).Take(5)
                .Select(job => new PendingJobDto(job.Id, job.Title, job.RecruiterId, job.CreatedAtUtc)).ToListAsync(cancellationToken),
            RecentReports = recent.Select(report => new RecentReportDto(report.Id, report.TargetType.ToString(),
                report.TargetId, report.Reason, report.Status.ToString(), report.CreatedAtUtc)).ToList()
        };
    }

    public async Task<SystemAdminDashboardDto> GetSystemAdminDashboardAsync(AnalyticsPeriod period, DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        var start = period.StartUtc;
        var end = period.EndUtcExclusive;
        var users = context.Users.AsNoTracking();
        var distribution = await users.GroupBy(user => user.Role.Name).OrderBy(group => group.Key)
            .Select(group => new UserRoleDistributionDto(group.Key, group.Count(),
                group.Count(user => user.AccountStatus == AccountStatus.Active && user.EmailVerifiedAtUtc != null),
                group.Count(user => user.CreatedAtUtc >= start && user.CreatedAtUtc < end)))
            .ToListAsync(cancellationToken);
        var growth = await users.Where(user => user.CreatedAtUtc >= start && user.CreatedAtUtc < end)
            .GroupBy(user => user.CreatedAtUtc.Date).Select(group => new
            {
                Date = group.Key,
                Count = group.Count(),
                JobSeekers = group.Count(user => user.Role.Name == "JOBSEEKER"),
                Recruiters = group.Count(user => user.Role.Name == "RECRUITER")
            })
            .ToListAsync(cancellationToken);
        var growthByDate = growth.ToDictionary(row => DateOnly.FromDateTime(row.Date));
        // Count each recorded actor once per day; system-only events have no active user.
        var activity = await context.SystemLogs.AsNoTracking()
            .Where(log => log.CreatedAtUtc >= start && log.CreatedAtUtc < end &&
                log.ActorUserId != null && log.ActorUserId != "")
            .GroupBy(log => log.CreatedAtUtc.Date)
            .Select(group => new { Date = group.Key, ActiveUsers = group.Select(log => log.ActorUserId).Distinct().Count() })
            .ToListAsync(cancellationToken);
        var activityByDate = activity.ToDictionary(row => DateOnly.FromDateTime(row.Date), row => row.ActiveUsers);
        var dayCount = period.ToDate.DayNumber - period.FromDate.DayNumber + 1;
        var previousStart = new DateTime(Math.Max(DateTime.MinValue.Ticks,
            start.Ticks - TimeSpan.FromDays(dayCount).Ticks), DateTimeKind.Utc);
        var previousNewUsers = await users.CountAsync(user =>
            user.CreatedAtUtc >= previousStart && user.CreatedAtUtc < start, cancellationToken);
        var backup = await context.BackupRecords.AsNoTracking().OrderByDescending(row => row.CreatedAtUtc)
            .ThenByDescending(row => row.Id).Select(row => new { row.Id, row.BackupName, row.Status, row.CreatedAtUtc })
            .FirstOrDefaultAsync(cancellationToken);
        return new()
        {
            Period = period, GeneratedAtUtc = nowUtc,
            TotalUsers = distribution.Sum(row => row.TotalUsers), ActiveUsers = distribution.Sum(row => row.ActiveUsers),
            NewUsers = distribution.Sum(row => row.NewUsers), PreviousNewUsers = previousNewUsers,
            RoleDistribution = distribution,
            AccountGrowth = Enumerable.Range(0, dayCount)
                .Select(offset => period.FromDate.AddDays(offset))
                .Select(date => new AccountGrowthDto(date, growthByDate.GetValueOrDefault(date)?.Count ?? 0,
                    growthByDate.GetValueOrDefault(date)?.JobSeekers ?? 0,
                    growthByDate.GetValueOrDefault(date)?.Recruiters ?? 0)).ToList(),
            ActiveUserTrend = Enumerable.Range(0, dayCount)
                .Select(offset => period.FromDate.AddDays(offset))
                .Select(date => new ActiveUserTrendDto(date, activityByDate.GetValueOrDefault(date))).ToList(),
            RecentActivities = await context.SystemLogs.AsNoTracking()
                .Where(row => row.CreatedAtUtc >= start && row.CreatedAtUtc < end)
                .OrderByDescending(row => row.CreatedAtUtc).ThenByDescending(row => row.Id).Take(10)
                .Select(row => new SystemActivityDto(row.Id, row.ActorUserId, row.EventType, row.CreatedAtUtc,
                    row.ActorDisplayName, row.Message))
                .ToListAsync(cancellationToken),
            LatestBackup = backup is null ? null : new(backup.Id, backup.BackupName, backup.Status.ToString(), backup.CreatedAtUtc)
        };
    }

    public Task<int> GetActiveUsersAsync(string? role, CancellationToken cancellationToken = default) =>
        GetActiveUsersAsync(role, null, cancellationToken);

    public Task<int> GetActiveUsersAsync(string? role, DateTime? asOfUtc, CancellationToken cancellationToken = default)
    {
        var users = context.Users.AsNoTracking().Where(user =>
            user.AccountStatus == AccountStatus.Active && user.EmailVerifiedAtUtc != null);
        if (asOfUtc.HasValue)
            users = users.Where(user => user.CreatedAtUtc < asOfUtc.Value);
        users = role is null
            ? users.Where(user => user.Role.Name == "JOBSEEKER" || user.Role.Name == "RECRUITER")
            : users.Where(user => user.Role.Name == role);
        return users.CountAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DailyActivityDto>> GetDailyActivityAsync(DateTime fromUtc, DateTime toUtcExclusive,
        DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        // Each query aggregates in MySQL. Only bounded daily groups are loaded, never entity histories.
        var rows = new Dictionary<DateOnly, DailyActivityDto>();
        DailyActivityDto Day(DateTime date)
        {
            var key = DateOnly.FromDateTime(date);
            if (!rows.TryGetValue(key, out var row))
                rows[key] = row = new() { Date = key, AggregatedAtUtc = nowUtc };
            return row;
        }
        var users = await context.Users.AsNoTracking()
            .Where(user => user.CreatedAtUtc >= fromUtc && user.CreatedAtUtc < toUtcExclusive)
            .GroupBy(user => new { Date = user.CreatedAtUtc.Date, Role = user.Role.Name })
            .Select(group => new { group.Key.Date, group.Key.Role, Count = group.Count() }).ToListAsync(cancellationToken);
        foreach (var row in users)
        {
            if (row.Role == "JOBSEEKER") Day(row.Date).NewJobSeekers = row.Count;
            if (row.Role == "RECRUITER") Day(row.Date).NewRecruiters = row.Count;
        }
        var jobs = await context.Jobs.AsNoTracking()
            .Where(job => job.CreatedAtUtc >= fromUtc && job.CreatedAtUtc < toUtcExclusive && job.Status != JobStatus.Draft)
            .GroupBy(job => job.CreatedAtUtc.Date).Select(group => new { Date = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        foreach (var row in jobs) Day(row.Date).JobsPosted = row.Count;
        var applications = await context.Applications.AsNoTracking()
            .Where(application => application.AppliedAtUtc >= fromUtc && application.AppliedAtUtc < toUtcExclusive)
            .GroupBy(application => application.AppliedAtUtc.Date)
            .Select(group => new { Date = group.Key, Count = group.Count(),
                Completed = group.Count(application => application.Status == ApplicationStatus.Completed) })
            .ToListAsync(cancellationToken);
        foreach (var row in applications)
        {
            Day(row.Date).Applications = row.Count;
            Day(row.Date).CompletedApplications = row.Completed;
        }
        var reports = await context.Reports.AsNoTracking()
            .Where(report => report.CreatedAtUtc >= fromUtc && report.CreatedAtUtc < toUtcExclusive)
            .GroupBy(report => new { Date = report.CreatedAtUtc.Date, report.TargetType })
            .Select(group => new { group.Key.Date, group.Key.TargetType, Count = group.Count() }).ToListAsync(cancellationToken);
        foreach (var row in reports)
        {
            var day = Day(row.Date);
            day.ReportsCreated += row.Count;
            switch (row.TargetType)
            {
                case ReportTargetType.Job: day.JobReports = row.Count; break;
                case ReportTargetType.Post: day.PostReports = row.Count; break;
                case ReportTargetType.Comment: day.CommentReports = row.Count; break;
                case ReportTargetType.User: day.UserReports = row.Count; break;
                case ReportTargetType.Application: day.ApplicationReports = row.Count; break;
                case ReportTargetType.Review: day.ReviewReports = row.Count; break;
            }
        }
        var purchases = await context.RecruiterPackagePurchases.AsNoTracking()
            .Where(purchase => purchase.PurchasedAtUtc >= fromUtc && purchase.PurchasedAtUtc < toUtcExclusive)
            .GroupBy(purchase => purchase.PurchasedAtUtc.Date)
            .Select(group => new { Date = group.Key, Count = group.Count(),
                Paid = group.Count(purchase => purchase.Status == PaymentStatus.Paid),
                Revenue = group.Sum(purchase => purchase.Status == PaymentStatus.Paid ? purchase.PricePaid : 0m) })
            .ToListAsync(cancellationToken);
        foreach (var row in purchases)
        {
            Day(row.Date).Transactions = row.Count;
            Day(row.Date).PaidTransactions = row.Paid;
            Day(row.Date).Revenue = row.Revenue;
        }
        return rows.Values.OrderBy(row => row.Date).ToList();
    }

    public async Task<JobPostingPerformanceDto> GetJobPostingPerformanceAsync(GetJobPostingPerformanceQuery query,
        AnalyticsPeriod period, DateTime nowUtc, int? exportLimit = null, CancellationToken cancellationToken = default)
    {
        var start = period.StartUtc;
        var end = period.EndUtcExclusive;
        // Include older postings that still receive applications or expire in the selected period.
        var jobs = context.Jobs.AsNoTracking().Where(job => job.CreatedAtUtc < end &&
            (job.CreatedAtUtc >= start || (job.ExpiredAtUtc >= start && job.ExpiredAtUtc < end) ||
                job.Applications.Any(application => application.AppliedAtUtc >= start && application.AppliedAtUtc < end)));
        if (query.CategoryId.HasValue) jobs = jobs.Where(job => job.CategoryId == query.CategoryId.Value);
        if (query.RecruiterId is not null)
        {
            var recruiterId = query.RecruiterId.Trim();
            jobs = jobs.Where(job => job.RecruiterId == recruiterId);
        }
        if (query.Status.HasValue) jobs = jobs.Where(job => job.Status == query.Status.Value);

        var applications = context.Applications.AsNoTracking().Where(application =>
            application.AppliedAtUtc >= start && application.AppliedAtUtc < end && jobs.Any(job => job.Id == application.JobId));
        var totals = await applications.GroupBy(_ => 1).Select(group => new
        {
            Applications = group.Count(),
            Selected = group.Count(application => application.Status == ApplicationStatus.Offered ||
                application.Status == ApplicationStatus.Confirmed || application.Status == ApplicationStatus.Completed ||
                application.Status == ApplicationStatus.NoShow),
            Hired = group.Count(application => application.Status == ApplicationStatus.Confirmed || application.Status == ApplicationStatus.Completed),
            Completed = group.Count(application => application.Status == ApplicationStatus.Completed)
        }).SingleOrDefaultAsync(cancellationToken);
        var trend = await applications.GroupBy(application => application.AppliedAtUtc.Date)
            .Select(group => new { Date = group.Key, Applications = group.Count(),
                Hired = group.Count(application => application.Status == ApplicationStatus.Confirmed || application.Status == ApplicationStatus.Completed) })
            .ToListAsync(cancellationToken);
        var trendByDate = trend.ToDictionary(row => DateOnly.FromDateTime(row.Date));

        var items = jobs.Select(job => new JobPostingPerformanceItemDto
        {
            JobId = job.Id, Title = job.Title, RecruiterId = job.RecruiterId, CompanyName = job.Recruiter.CompanyName,
            CategoryId = job.CategoryId, CategoryName = job.Category.Name, Status = job.Status, IsHidden = job.IsHidden,
            CreatedAtUtc = job.CreatedAtUtc, ExpiredAtUtc = job.ExpiredAtUtc,
            Vacancies = job.JobTimeSlots.Sum(slot => (int?)slot.Vacancies) ?? 0,
            Applications = job.Applications.Count(application => application.AppliedAtUtc >= start && application.AppliedAtUtc < end),
            SelectedApplications = job.Applications.Count(application => application.AppliedAtUtc >= start && application.AppliedAtUtc < end &&
                (application.Status == ApplicationStatus.Offered || application.Status == ApplicationStatus.Confirmed ||
                 application.Status == ApplicationStatus.Completed || application.Status == ApplicationStatus.NoShow)),
            HiredApplications = job.Applications.Count(application => application.AppliedAtUtc >= start && application.AppliedAtUtc < end &&
                (application.Status == ApplicationStatus.Confirmed || application.Status == ApplicationStatus.Completed)),
            CompletedApplications = job.Applications.Count(application => application.AppliedAtUtc >= start && application.AppliedAtUtc < end &&
                application.Status == ApplicationStatus.Completed)
        });
        var sorted = query.SortBy switch
        {
            JobPerformanceSort.Hired => items.OrderByDescending(row => row.HiredApplications).ThenByDescending(row => row.Applications),
            JobPerformanceSort.Newest => items.OrderByDescending(row => row.CreatedAtUtc),
            _ => items.OrderByDescending(row => row.Applications)
        };
        var totalJobs = await jobs.CountAsync(cancellationToken);
        var expiredJobs = await jobs.CountAsync(job => job.Status == JobStatus.Expired || job.ExpiredAtUtc <= nowUtc, cancellationToken);
        var page = exportLimit.HasValue ? 1 : query.PageNumber;
        var pageSize = exportLimit ?? query.PageSize;
        var pageItems = await sorted.ThenByDescending(row => row.JobId).Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return new()
        {
            Period = period, GeneratedAtUtc = nowUtc, TotalJobs = totalJobs, ExpiredJobs = expiredJobs,
            Applications = totals?.Applications ?? 0, SelectedApplications = totals?.Selected ?? 0,
            HiredApplications = totals?.Hired ?? 0, CompletedApplications = totals?.Completed ?? 0,
            Jobs = new PaginatedResult<JobPostingPerformanceItemDto>(pageItems, totalJobs, page, pageSize),
            Activity = Enumerable.Range(0, period.ToDate.DayNumber - period.FromDate.DayNumber + 1)
                .Select(offset => period.FromDate.AddDays(offset)).Select(date => new JobApplicationTrendDto(date,
                    trendByDate.GetValueOrDefault(date)?.Applications ?? 0, trendByDate.GetValueOrDefault(date)?.Hired ?? 0)).ToList()
        };
    }
}
