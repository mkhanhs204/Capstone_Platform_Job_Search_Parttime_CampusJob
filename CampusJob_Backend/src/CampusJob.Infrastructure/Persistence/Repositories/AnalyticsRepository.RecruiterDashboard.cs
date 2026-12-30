using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed partial class AnalyticsRepository
{
    public async Task<RecruiterDashboardDto> GetRecruiterDashboardAsync(
        string recruiterId,
        string? range = null,
        CancellationToken cancellationToken = default)
    {
        var jobsQuery = context.Jobs.AsNoTracking().Where(j => j.RecruiterId == recruiterId);
        var appsQuery = context.Applications.AsNoTracking().Where(a => a.Job.RecruiterId == recruiterId);

        var normalizedRange = (range ?? "7d").Trim().ToLowerInvariant();
        var vnNow = DateTime.UtcNow.AddHours(7);
        var todayVn = vnNow.Date;
        var rangeStartUtc = normalizedRange switch
        {
            "today" => todayVn.AddHours(-7),
            "30d" => todayVn.AddDays(-29).AddHours(-7),
            _ => todayVn.AddDays(-6).AddHours(-7),
        };
        var rangeEndUtc = todayVn.AddDays(1).AddHours(-7);
        var rangeAppsQuery = appsQuery.Where(a => a.AppliedAtUtc >= rangeStartUtc && a.AppliedAtUtc < rangeEndUtc);

        var nowUtc = DateTime.UtcNow;
        var activeOpenJobsQuery = jobsQuery
            .Where(j => j.Status == JobStatus.Open
                && !j.IsHidden
                && (j.ExpiredAtUtc == null || j.ExpiredAtUtc > nowUtc))
            .Where(JobPublicationRules.ModerationApproved);

        var openJobsCount = await activeOpenJobsQuery.CountAsync(cancellationToken);
        var totalJobsCount = await jobsQuery.CountAsync(cancellationToken);

        // Hồ sơ chờ xử lý (backlog hiện hành) chỉ đếm các đơn Pending thuộc tin còn mở để có thể gửi lời mời.
        var actionablePendingAppsQuery = appsQuery.Where(a =>
            a.Status == ApplicationStatus.Pending
            && a.Job.Status == JobStatus.Open
            && (a.Job.ExpiredAtUtc == null || a.Job.ExpiredAtUtc > nowUtc)
            && a.Job.ManagerModerationStatus != JobManagerModerationStatus.Rejected
            && a.Job.AiModerationStatus != JobAiModerationStatus.Rejected);
        var pendingCount = await actionablePendingAppsQuery.CountAsync(cancellationToken);
        var rangePendingCount = await rangeAppsQuery.CountAsync(a => a.Status == ApplicationStatus.Pending, cancellationToken);
        var offeredCount = await rangeAppsQuery.CountAsync(a => a.Status == ApplicationStatus.Offered, cancellationToken);
        var confirmedCount = await rangeAppsQuery.CountAsync(a => a.Status == ApplicationStatus.Confirmed, cancellationToken);
        var completedCount = await rangeAppsQuery.CountAsync(a => a.Status == ApplicationStatus.Completed, cancellationToken);
        var rejectedCount = await rangeAppsQuery.CountAsync(
            a => a.Status == ApplicationStatus.Rejected
                || a.Status == ApplicationStatus.Declined
                || a.Status == ApplicationStatus.CancelledConflict
                || a.Status == ApplicationStatus.Withdrawn
                || a.Status == ApplicationStatus.OfferExpired
                || a.Status == ApplicationStatus.NoShow,
            cancellationToken);
        var totalApplicationsCount = await rangeAppsQuery.CountAsync(cancellationToken);

        var quota = await context.RecruiterQuotas.AsNoTracking()
            .FirstOrDefaultAsync(q => q.RecruiterId == recruiterId, cancellationToken);
        var quotaDto = new RecruiterDashboardQuotaDto(
            quota?.NormalPostsRemaining ?? 0,
            quota?.UrgentPostsRemaining ?? 0
        );

        var recentPending = await actionablePendingAppsQuery
            .OrderByDescending(a => a.AppliedAtUtc)
            .ThenByDescending(a => a.Id)
            .Take(5)
            .AsSplitQuery()
            .Select(a => new
            {
                Candidate = new RecruiterDashboardPendingCandidateDto(
                    a.Id,
                    a.JobId,
                    a.Job.Title,
                    a.JobSeekerId,
                    a.JobSeeker.User.FullName ?? a.JobSeeker.User.Username,
                    a.JobSeeker.User.AvatarUrl,
                    a.AppliedAtUtc,
                    a.AiScreeningTask != null ? a.AiScreeningTask.Status.ToString() : null,
                    0,
                    a.Job.JobCandidateCriteria.Count),
                Criteria = a.Job.JobCandidateCriteria.ToList(),
                Results = a.ApplicationCriteriaResults.ToList()
            })
            .ToListAsync(cancellationToken);
        var generalThreshold = recentPending.Any(item => item.Results.Any(result => result.MatchPercentage.HasValue))
            ? (await new CandidateScoringSettingsRepository(context).GetAsync(cancellationToken)).GeneralCriterionPassThreshold
            : CandidateScoringSettings.DefaultGeneralCriterionPassThreshold;
        var recentPendingCandidates = recentPending.Select(item =>
        {
            var generalIds = CandidateScoringRules.GetGeneralCriterionIds(new Job
            {
                Title = item.Candidate.JobTitle,
                JobCandidateCriteria = item.Criteria
            }).ToHashSet();
            var scoredIds = CandidateMatchPercentage.Scored(item.Criteria).Select(criterion => criterion.Id).ToHashSet();
            return item.Candidate with
            {
                TotalCriteriaCount = scoredIds.Count,
                AppliedAtUtc = DateTime.SpecifyKind(item.Candidate.AppliedAtUtc, DateTimeKind.Utc),
                MatchedCriteriaCount = item.Results.Count(result => scoredIds.Contains(result.CriterionId) &&
                    CandidateScoringRules.GetCriterionMatchStatus(result, generalIds.Contains(result.CriterionId), generalThreshold)
                    == CriteriaMatchStatus.Match)
            };
        }).ToList();

        var recentJobs = (await activeOpenJobsQuery
            .OrderByDescending(j => j.CreatedAtUtc)
            .Take(5)
            .Select(j => new RecruiterDashboardRecentJobDto(
                j.Id,
                j.Title,
                (int)j.Status,
                j.Status.ToString(),
                j.CreatedAtUtc,
                j.Applications.Count,
                j.JobType == JobType.RecurringParttime ? j.RecurringShifts.Count : j.JobTimeSlots.Count
            ))
            .ToListAsync(cancellationToken))
            .Select(j => j with { CreatedAtUtc = DateTime.SpecifyKind(j.CreatedAtUtc, DateTimeKind.Utc) })
            .ToList();

        List<RecruiterDashboardTrendDto> weeklyTrends;

        if (normalizedRange == "today")
        {
            var startUtc = todayVn.AddHours(-7);
            var endUtc = startUtc.AddDays(1);
            var appTimes = await appsQuery
                .Where(a => a.AppliedAtUtc >= startUtc && a.AppliedAtUtc < endUtc)
                .Select(a => a.AppliedAtUtc)
                .ToListAsync(cancellationToken);

            var bucketCounts = appTimes
                .GroupBy(t => t.AddHours(7).Hour / 4)
                .ToDictionary(g => g.Key, g => g.Count());

            weeklyTrends = Enumerable.Range(0, 6)
                .Select(bucket =>
                {
                    var hour = bucket * 4;
                    var count = bucketCounts.TryGetValue(bucket, out var c) ? c : 0;
                    return new RecruiterDashboardTrendDto(todayVn.ToString("yyyy-MM-dd"), $"{hour:D2}h", count);
                })
                .ToList();
        }
        else if (normalizedRange == "30d")
        {
            var startVn = todayVn.AddDays(-29);
            var startUtc = startVn.AddHours(-7);
            var endUtc = todayVn.AddDays(1).AddHours(-7);

            var appDates = await appsQuery
                .Where(a => a.AppliedAtUtc >= startUtc && a.AppliedAtUtc < endUtc)
                .Select(a => a.AppliedAtUtc)
                .ToListAsync(cancellationToken);

            var trendGroups = appDates
                .GroupBy(d => d.AddHours(7).Date)
                .ToDictionary(g => g.Key, g => g.Count());

            weeklyTrends = Enumerable.Range(0, 30)
                .Select(offset =>
                {
                    var date = startVn.AddDays(offset);
                    var count = trendGroups.TryGetValue(date, out var c) ? c : 0;
                    return new RecruiterDashboardTrendDto(date.ToString("yyyy-MM-dd"), date.ToString("dd/MM"), count);
                })
                .ToList();
        }
        else
        {
            var startVn = todayVn.AddDays(-6);
            var startUtc = startVn.AddHours(-7);
            var endUtc = todayVn.AddDays(1).AddHours(-7);

            var appDates = await appsQuery
                .Where(a => a.AppliedAtUtc >= startUtc && a.AppliedAtUtc < endUtc)
                .Select(a => a.AppliedAtUtc)
                .ToListAsync(cancellationToken);

            var trendGroups = appDates
                .GroupBy(d => d.AddHours(7).Date)
                .ToDictionary(g => g.Key, g => g.Count());

            weeklyTrends = Enumerable.Range(0, 7)
                .Select(offset =>
                {
                    var date = startVn.AddDays(offset);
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
        }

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
            weeklyTrends,
            rangePendingCount
        );
    }
}
