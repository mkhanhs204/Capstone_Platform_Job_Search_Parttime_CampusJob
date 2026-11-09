using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed partial class AnalyticsRepository
{
    public async Task<RecruiterDashboardDto> GetRecruiterDashboardAsync(string recruiterId, CancellationToken cancellationToken = default)
    {
        var jobsQuery = context.Jobs.AsNoTracking().Where(j => j.RecruiterId == recruiterId);
        var appsQuery = context.Applications.AsNoTracking().Where(a => a.Job.RecruiterId == recruiterId);

        var openJobsCount = await jobsQuery.CountAsync(j => j.Status == JobStatus.Open, cancellationToken);
        var totalJobsCount = await jobsQuery.CountAsync(cancellationToken);

        var pendingCount = await appsQuery.CountAsync(a => a.Status == ApplicationStatus.Pending, cancellationToken);
        var offeredCount = await appsQuery.CountAsync(a => a.Status == ApplicationStatus.Offered, cancellationToken);
        var confirmedCount = await appsQuery.CountAsync(a => a.Status == ApplicationStatus.Confirmed, cancellationToken);
        var completedCount = await appsQuery.CountAsync(a => a.Status == ApplicationStatus.Completed, cancellationToken);
        var rejectedCount = await appsQuery.CountAsync(a => a.Status == ApplicationStatus.Rejected || a.Status == ApplicationStatus.Declined || a.Status == ApplicationStatus.CancelledConflict || a.Status == ApplicationStatus.Withdrawn, cancellationToken);
        var totalApplicationsCount = await appsQuery.CountAsync(cancellationToken);

        var quota = await context.RecruiterQuotas.AsNoTracking()
            .FirstOrDefaultAsync(q => q.RecruiterId == recruiterId, cancellationToken);
        var quotaDto = new RecruiterDashboardQuotaDto(
            quota?.NormalPostsRemaining ?? 0,
            quota?.UrgentPostsRemaining ?? 0
        );

        var recentPendingCandidates = await appsQuery
            .Where(a => a.Status == ApplicationStatus.Pending)
            .OrderByDescending(a => a.AppliedAtUtc)
            .Take(5)
            .Select(a => new RecruiterDashboardPendingCandidateDto(
                a.Id,
                a.JobId,
                a.Job.Title,
                a.JobSeekerId,
                a.JobSeeker.User.FullName ?? a.JobSeeker.User.Username,
                a.JobSeeker.User.AvatarUrl,
                a.AppliedAtUtc,
                a.AiScreeningTask != null ? a.AiScreeningTask.Status.ToString() : null,
                a.ApplicationCriteriaResults.Count(r => r.MatchStatus == CriteriaMatchStatus.Match),
                a.ApplicationCriteriaResults.Count()
            ))
            .ToListAsync(cancellationToken);

        var recentJobs = await jobsQuery
            .OrderByDescending(j => j.CreatedAtUtc)
            .Take(5)
            .Select(j => new RecruiterDashboardRecentJobDto(
                j.Id,
                j.Title,
                (int)j.Status,
                j.Status.ToString(),
                j.CreatedAtUtc,
                j.Applications.Count,
                j.JobTimeSlots.Count
            ))
            .ToListAsync(cancellationToken);

        var todayUtc = DateTime.UtcNow.Date;
        var sevenDaysAgoUtc = todayUtc.AddDays(-6);
        var nextDayUtc = todayUtc.AddDays(1);

        var appDates = await appsQuery
            .Where(a => a.AppliedAtUtc >= sevenDaysAgoUtc && a.AppliedAtUtc < nextDayUtc)
            .Select(a => a.AppliedAtUtc)
            .ToListAsync(cancellationToken);

        var trendGroups = appDates
            .GroupBy(d => d.Date)
            .ToDictionary(g => g.Key, g => g.Count());

        var weeklyTrends = Enumerable.Range(0, 7)
            .Select(offset =>
            {
                var date = sevenDaysAgoUtc.AddDays(offset);
                var count = trendGroups.TryGetValue(date, out var c) ? c : 0;
                var dayLabel = date.DayOfWeek switch
                {
                    DayOfWeek.Monday => "T2",
                    DayOfWeek.Tuesday => "T3",
                    DayOfWeek.Wednesday => "T4",
                    DayOfWeek.Thursday => "T5",
                    DayOfWeek.Friday => "T6",
                    DayOfWeek.Saturday => "T7",
                    _ => "CN"
                };
                return new RecruiterDashboardTrendDto(date.ToString("yyyy-MM-dd"), dayLabel, count);
            })
            .ToList();

        return new RecruiterDashboardDto(
            openJobsCount,
            totalJobsCount,
            pendingCount,
            offeredCount,
            confirmedCount,
            completedCount,
            rejectedCount,
            totalApplicationsCount,
            quotaDto,
            recentPendingCandidates,
            recentJobs,
            weeklyTrends
        );
    }
}
