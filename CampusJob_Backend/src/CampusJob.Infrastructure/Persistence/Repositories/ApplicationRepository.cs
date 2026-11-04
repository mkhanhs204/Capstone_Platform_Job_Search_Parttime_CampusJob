using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class ApplicationRepository : IApplicationRepository
{
    private readonly CampusJobDbContext _dbContext;

    public ApplicationRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Domain.Entities.Application?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.User)
            .Include(a => a.JobTimeSlot)
                .ThenInclude(ts => ts.Job)
                    .ThenInclude(j => j.Recruiter)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Domain.Entities.Application>> GetBySeekerIdAsync(string seekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .Include(a => a.JobTimeSlot)
                .ThenInclude(ts => ts.Job)
                    .ThenInclude(j => j.Recruiter)
            .Where(a => a.JobSeekerId == seekerId)
            .OrderByDescending(a => a.AppliedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Domain.Entities.Application>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.User)
            .Where(a => a.JobTimeSlotId == timeSlotId)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Domain.Entities.Application application, CancellationToken cancellationToken = default)
    {
        await _dbContext.Applications.AddAsync(application, cancellationToken);
    }

    public Task UpdateAsync(Domain.Entities.Application application, CancellationToken cancellationToken = default)
    {
        _dbContext.Applications.Update(application);
        return Task.CompletedTask;
    }

    public async Task<bool> HasAlreadyAppliedAsync(string seekerId, long timeSlotId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .AnyAsync(a => a.JobSeekerId == seekerId && a.JobTimeSlotId == timeSlotId, cancellationToken);
    }

    public async Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetJobCandidatesPagedAsync(
        long jobId,
        long? jobTimeSlotId,
        ApplicationStatus? status,
        string? keyword,
        IReadOnlyCollection<long>? matchedCriterionIds,
        bool matchAllCriteria,
        AiScreeningTaskStatus? aiScreeningStatus,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Applications.AsNoTracking().Where(a => a.JobId == jobId);
        if (jobTimeSlotId.HasValue)
        {
            query = query.Where(a => a.JobTimeSlotId == jobTimeSlotId.Value);
        }
        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var normalizedKeyword = keyword.Trim().ToLower();
            query = query.Where(a =>
                (a.JobSeeker.User.FullName != null && a.JobSeeker.User.FullName.ToLower().Contains(normalizedKeyword)) ||
                a.JobSeeker.User.Username.ToLower().Contains(normalizedKeyword) ||
                a.JobSeeker.User.Email.ToLower().Contains(normalizedKeyword));
        }
        // Loc theo tien trinh AI (PENDING, PROCESSING, COMPLETED, FAILED)
        if (aiScreeningStatus.HasValue)
        {
            if (aiScreeningStatus.Value == AiScreeningTaskStatus.Pending)
            {
                query = query.Where(a => a.AiScreeningTask == null || a.AiScreeningTask.Status == AiScreeningTaskStatus.Pending);
            }
            else
            {
                query = query.Where(a => a.AiScreeningTask != null && a.AiScreeningTask.Status == aiScreeningStatus.Value);
            }
        }

        // Loc theo danh sach tieu chi dat MATCH (AND hoac OR) tren bang application_criteria_results
        if (matchedCriterionIds is { Count: > 0 })
        {
            var distinctCriterionIds = matchedCriterionIds.Distinct().ToList();
            if (matchAllCriteria)
            {
                var expectedMatchCount = distinctCriterionIds.Count;
                query = query.Where(a =>
                    a.ApplicationCriteriaResults.Count(cr =>
                        distinctCriterionIds.Contains(cr.CriterionId) &&
                        cr.MatchStatus == CriteriaMatchStatus.Match) == expectedMatchCount);
            }
            else
            {
                query = query.Where(a =>
                    a.ApplicationCriteriaResults.Any(cr =>
                        distinctCriterionIds.Contains(cr.CriterionId) &&
                        cr.MatchStatus == CriteriaMatchStatus.Match));
            }
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .AsSplitQuery()
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.User)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.JobSeekerSkills)
                    .ThenInclude(jss => jss.Skill)
            .Include(a => a.JobTimeSlot)
                .ThenInclude(ts => ts.Applications)
            .Include(a => a.AiScreeningTask)
            .Include(a => a.ApplicationCriteriaResults)
            .Include(a => a.Review)
            .OrderByDescending(a => a.AppliedAtUtc)
            .ThenByDescending(a => a.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, totalCount);
    }

    public async Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(IReadOnlyCollection<string> jobSeekerIds, CancellationToken cancellationToken = default)
    {
        if (jobSeekerIds.Count == 0)
        {
            return new Dictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>();
        }
        var distinctIds = jobSeekerIds.Distinct().ToList();
        var appStats = await _dbContext.Applications
            .AsNoTracking()
            .Where(a => distinctIds.Contains(a.JobSeekerId) && (a.Status == ApplicationStatus.Completed || a.Status == ApplicationStatus.NoShow))
            .GroupBy(a => a.JobSeekerId)
            .Select(g => new
            {
                JobSeekerId = g.Key,
                CompletedCount = g.Count(x => x.Status == ApplicationStatus.Completed),
                NoShowCount = g.Count(x => x.Status == ApplicationStatus.NoShow)
            })
            .ToDictionaryAsync(x => x.JobSeekerId, cancellationToken);
        var reviewStats = await _dbContext.Reviews
            .AsNoTracking()
            .Where(r => distinctIds.Contains(r.JobSeekerId) && !r.IsHidden)
            .GroupBy(r => r.JobSeekerId)
            .Select(g => new
            {
                JobSeekerId = g.Key,
                AverageRating = g.Average(r => (double)r.Rating),
                TotalReviews = g.Count()
            })
            .ToDictionaryAsync(x => x.JobSeekerId, cancellationToken);
        var result = new Dictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>();
        foreach (var seekerId in distinctIds)
        {
            appStats.TryGetValue(seekerId, out var aStat);
            reviewStats.TryGetValue(seekerId, out var rStat);
            double? avgRating = rStat != null ? Math.Round(rStat.AverageRating, 2) : null;
            result[seekerId] = (
                avgRating,
                rStat?.TotalReviews ?? 0,
                aStat?.CompletedCount ?? 0,
                aStat?.NoShowCount ?? 0);
        }
        return result;
    }

    public async Task<Domain.Entities.Application?> GetCandidateApplicationDetailAsync(long jobId, long applicationId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .AsNoTracking()
            .AsSplitQuery()
            .Include(a => a.Job).ThenInclude(j => j.JobCandidateCriteria)
            .Include(a => a.JobTimeSlot).ThenInclude(ts => ts.Applications)
            .Include(a => a.JobSeeker).ThenInclude(js => js.User)
            .Include(a => a.JobSeeker).ThenInclude(js => js.JobSeekerSkills).ThenInclude(jss => jss.Skill)
            .Include(a => a.JobSeeker).ThenInclude(js => js.JobSeekerPortfolioMedia)
            .Include(a => a.AiScreeningTask)
            .Include(a => a.ApplicationCriteriaResults)
            .Include(a => a.ApplicationStatusHistories)
            .Include(a => a.Review)
            .FirstOrDefaultAsync(a => a.Id == applicationId && a.JobId == jobId, cancellationToken);
    }

    public async Task<Domain.Entities.Application?> GetApplicationWithShiftAsync(long jobId, long applicationId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .Include(a => a.JobTimeSlot)
                .ThenInclude(ts => ts.Applications)
            .Include(a => a.Review)
            .FirstOrDefaultAsync(a => a.Id == applicationId && a.JobId == jobId, cancellationToken);
    }

    public async Task AddStatusHistoryAsync(ApplicationStatusHistory history, CancellationToken cancellationToken = default)
    {
        await _dbContext.ApplicationStatusHistories.AddAsync(history, cancellationToken);
    }

    public async Task AddNotificationWithOutboxAsync(Notification notification, NotificationOutbox outbox, CancellationToken cancellationToken = default)
    {
        // Chong lap EventKey trong notification_outbox
        var exists = await _dbContext.NotificationOutboxes
            .AnyAsync(o => o.EventKey == outbox.EventKey, cancellationToken);
        if (!exists)
        {
            await _dbContext.Notifications.AddAsync(notification, cancellationToken);
            await _dbContext.NotificationOutboxes.AddAsync(outbox, cancellationToken);
        }
    }

    public async Task<IReadOnlyList<Domain.Entities.Application>> GetCompletedApplicationsPendingReviewReminderAsync(
        DateTime completedBeforeUtc,
        int batchSize = 50,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .AsNoTracking()
            .Include(a => a.Job)
            .Include(a => a.JobTimeSlot)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.User)
            .Where(a =>
                a.Status == ApplicationStatus.Completed &&
                a.Review == null &&
                (!a.CompletedAtUtc.HasValue || a.CompletedAtUtc.Value <= completedBeforeUtc) &&
                !_dbContext.NotificationOutboxes.Any(o =>
                    o.ApplicationId == a.Id &&
                    o.EventType == "POST_JOB_REVIEW_REMINDER"))
            .OrderBy(a => a.CompletedAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Domain.Entities.Application>> GetConfirmedApplicationsOverdueForCompletionAsync(
        DateTime shiftEndedBeforeUtc,
        int batchSize = 50,
        CancellationToken cancellationToken = default)
    {
        // Quy doi moc shiftEndedBeforeUtc sang gio Viet Nam (UTC+7) de so sanh voi WorkDate va EndTime cua ca lam
        var cutoffVietnamLocal = shiftEndedBeforeUtc.AddHours(7);
        var cutoffDate = DateOnly.FromDateTime(cutoffVietnamLocal);
        var cutoffTime = cutoffVietnamLocal.TimeOfDay;

        return await _dbContext.Applications
            .Include(a => a.Job)
            .Include(a => a.JobTimeSlot)
            .Where(a =>
                a.Status == ApplicationStatus.Confirmed &&
                a.JobTimeSlot != null &&
                (a.JobTimeSlot.WorkDate < cutoffDate ||
                 (a.JobTimeSlot.WorkDate == cutoffDate && a.JobTimeSlot.EndTime <= cutoffTime)))
            .OrderBy(a => a.JobTimeSlot.WorkDate)
            .ThenBy(a => a.JobTimeSlot.EndTime)
            .ThenBy(a => a.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AiScreeningTask>> ClaimEligibleAiScreeningTasksAsync(string workerId, DateTime nowUtc, TimeSpan leaseDuration, int batchSize = 10, CancellationToken cancellationToken = default)
    {
        var eligibleTasks = await _dbContext.AiScreeningTasks
            .Where(t =>
                (t.Status == AiScreeningTaskStatus.Pending &&
                 (!t.NextRetryAtUtc.HasValue || t.NextRetryAtUtc.Value <= nowUtc) &&
                 (!t.LockedUntil.HasValue || t.LockedUntil.Value <= nowUtc))
                ||
                (t.Status == AiScreeningTaskStatus.Processing &&
                 t.LockedUntil.HasValue &&
                 t.LockedUntil.Value <= nowUtc))
            .OrderBy(t => t.CreatedAtUtc)
            .ThenBy(t => t.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (eligibleTasks.Count == 0)
        {
            return Array.Empty<AiScreeningTask>();
        }

        var lockedUntilUtc = nowUtc.Add(leaseDuration);
        foreach (var task in eligibleTasks)
        {
            task.Status = AiScreeningTaskStatus.Processing;
            task.WorkerId = workerId;
            task.LockedUntil = lockedUntilUtc;
            task.StartedAtUtc ??= nowUtc;
            task.UpdatedAtUtc = nowUtc;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return eligibleTasks;
    }

    public async Task<Domain.Entities.Application?> GetApplicationForAiScreeningAsync(long applicationId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .AsSplitQuery()
            .Include(a => a.Job)
                .ThenInclude(j => j.JobCandidateCriteria)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.JobSeekerPortfolioMedia)
            .Include(a => a.AiScreeningTask)
            .Include(a => a.ApplicationCriteriaResults)
            .FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken);
    }

    public async Task UpsertApplicationCriteriaResultsAsync(long applicationId, IReadOnlyList<ApplicationCriteriaResult> evaluations, CancellationToken cancellationToken = default)
    {
        if (evaluations.Count == 0)
        {
            return;
        }

        var existingResults = await _dbContext.ApplicationCriteriaResults
            .Where(r => r.ApplicationId == applicationId)
            .ToListAsync(cancellationToken);

        var existingByCriterionId = existingResults
            .GroupBy(r => r.CriterionId)
            .ToDictionary(g => g.Key, g => g.First());

        // Deduplicate neu danh sach dau vao trung CriterionId
        var distinctEvaluations = evaluations
            .GroupBy(e => e.CriterionId)
            .Select(g => g.Last())
            .ToList();

        foreach (var incoming in distinctEvaluations)
        {
            var sanitizedReason = string.IsNullOrWhiteSpace(incoming.AiReason)
                ? null
                : incoming.AiReason.Trim().Length > 1000
                    ? incoming.AiReason.Trim()[..1000]
                    : incoming.AiReason.Trim();

            if (existingByCriterionId.TryGetValue(incoming.CriterionId, out var existing))
            {
                existing.MatchStatus = incoming.MatchStatus;
                existing.AiReason = sanitizedReason;
                existing.EvaluatedAtUtc = incoming.EvaluatedAtUtc;
            }
            else
            {
                await _dbContext.ApplicationCriteriaResults.AddAsync(new ApplicationCriteriaResult
                {
                    ApplicationId = applicationId,
                    CriterionId = incoming.CriterionId,
                    MatchStatus = incoming.MatchStatus,
                    AiReason = sanitizedReason,
                    EvaluatedAtUtc = incoming.EvaluatedAtUtc
                }, cancellationToken);
            }
        }
    }
}