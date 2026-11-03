using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Offers.Models;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using CampusJob.Domain.Enums;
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
            .Where(a => a.JobSeekerId == seekerId)
            .ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetMyApplicationsPagedAsync(
        string jobSeekerId, ApplicationStatus? status, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default)
    {
        // History remains available when the posting is hidden or no longer public.
        var query = _dbContext.Applications.AsNoTracking()
            .Where(application => application.JobSeekerId == jobSeekerId);

        if (status.HasValue)
            query = query.Where(application => application.Status == status.Value);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Include(application => application.JobTimeSlot)
                .ThenInclude(shift => shift.Job)
                    .ThenInclude(job => job.Recruiter)
            .OrderByDescending(application => application.AppliedAtUtc)
            .ThenByDescending(application => application.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<OfferInboxEntry> Items, int TotalCount)> GetMyOffersPagedAsync(
        string jobSeekerId, ApplicationStatus? status, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default)
    {
        // Keep history for hidden/expired jobs. Offer-only states also identify legacy rows with missing timestamps.
        var query = _dbContext.Applications.AsNoTracking().Where(application => application.JobSeekerId == jobSeekerId &&
            (application.OfferedAtUtc.HasValue || application.Status == ApplicationStatus.Offered ||
             application.Status == ApplicationStatus.Declined || application.Status == ApplicationStatus.OfferExpired ||
             application.Status == ApplicationStatus.CancelledConflict ||
             application.ApplicationStatusHistories.Any(history => history.NewStatus == "OFFERED" || history.OldStatus == "OFFERED")));
        if (status.HasValue) query = query.Where(application => application.Status == status.Value);
        var count = await query.CountAsync(cancellationToken);
        var items = await query
            .Include(application => application.Job).ThenInclude(job => job.Recruiter)
            .Include(application => application.JobTimeSlot)
            .OrderByDescending(application => application.OfferedAtUtc).ThenByDescending(application => application.Id)
            .Skip((pageNumber - 1) * pageSize).Take(pageSize)
            .Select(application => new OfferInboxEntry(application, _dbContext.Applications.Any(other =>
                other.JobSeekerId == jobSeekerId && other.Id != application.Id && other.Status == ApplicationStatus.Confirmed &&
                other.JobTimeSlot.WorkDate == application.JobTimeSlot.WorkDate &&
                other.JobTimeSlot.StartTime < application.JobTimeSlot.EndTime &&
                application.JobTimeSlot.StartTime < other.JobTimeSlot.EndTime)))
            .ToListAsync(cancellationToken);
        return (items, count);
    }

    public Task<Domain.Entities.Application?> GetMyApplicationDetailAsync(long applicationId, string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Applications.AsNoTracking()
            .Include(application => application.Job)
                .ThenInclude(job => job.Recruiter)
            .Include(application => application.JobTimeSlot)
            .Include(application => application.ApplicationStatusHistories)
            .Include(application => application.ApplicationCriteriaResults)
                .ThenInclude(result => result.Criterion)
            .Include(application => application.AiScreeningTask)
            .AsSplitQuery()
            .SingleOrDefaultAsync(application => application.Id == applicationId && application.JobSeekerId == jobSeekerId,
                cancellationToken);
    }

    public async Task<IReadOnlyList<Domain.Entities.Application>> GetMyOverlappingApplicationsAsync(string owner,
        DateOnly date, TimeSpan start, TimeSpan end, CancellationToken cancellationToken = default) =>
        await _dbContext.Applications.AsNoTracking().Include(item => item.Job).ThenInclude(job => job.Recruiter)
            .Include(item => item.JobTimeSlot)
            .Where(item => item.JobSeekerId == owner &&
                (item.Status == ApplicationStatus.Pending || item.Status == ApplicationStatus.Offered || item.Status == ApplicationStatus.Confirmed) &&
                item.JobTimeSlot.WorkDate == date && item.JobTimeSlot.StartTime < end && start < item.JobTimeSlot.EndTime)
            .OrderBy(item => item.Id).ToListAsync(cancellationToken);

    public async Task<Domain.Entities.Application?> GetMyApplicationForUpdateAsync(long applicationId, string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Application mutation reads require an active transaction.");
        var alreadyTracked = _dbContext.Applications.Local.Any(application => application.Id == applicationId);
        var rows = await _dbContext.Applications
            .FromSqlInterpolated($"SELECT * FROM applications WHERE id = {applicationId} AND jobseeker_id = {jobSeekerId} FOR UPDATE")
            .AsTracking().ToListAsync(cancellationToken);
        var application = rows.SingleOrDefault();
        if (application is null) return null;
        // Refresh original values too if this context previously read an older state.
        if (alreadyTracked) await _dbContext.Entry(application).ReloadAsync(cancellationToken);
        await _dbContext.Entry(application).Reference(item => item.Job).LoadAsync(cancellationToken);
        await _dbContext.Entry(application).Reference(item => item.JobTimeSlot).LoadAsync(cancellationToken);
        if (alreadyTracked && application.JobTimeSlot is not null)
            await _dbContext.Entry(application.JobTimeSlot).ReloadAsync(cancellationToken);
        return application;
    }

    public async Task<(bool Exists, string? CvSnapshotUrl)> GetMyApplicationCvSnapshotAsync(long applicationId, string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        var application = await _dbContext.Applications.AsNoTracking()
            .Where(application => application.Id == applicationId && application.JobSeekerId == jobSeekerId)
            .Select(application => new { application.CvSnapshotUrl })
            .SingleOrDefaultAsync(cancellationToken);

        return application is null ? (false, null) : (true, application.CvSnapshotUrl);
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

    public Task<bool> HasConfirmedShiftConflictAsync(string jobSeekerId, DateOnly workDate, TimeSpan startTime, TimeSpan endTime,
        CancellationToken cancellationToken = default) =>
        _dbContext.Applications.AsNoTracking().AnyAsync(application =>
            application.JobSeekerId == jobSeekerId && application.Status == ApplicationStatus.Confirmed &&
            application.JobTimeSlot.WorkDate == workDate &&
            application.JobTimeSlot.StartTime < endTime && application.JobTimeSlot.EndTime > startTime,
            cancellationToken);

    public async Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetJobCandidatesPagedAsync(long jobId, long? jobTimeSlotId, ApplicationStatus? status, string? keyword, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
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
        DateTime shiftEndedBeforeUtc, int batchSize = 50, CancellationToken cancellationToken = default,
        long afterApplicationId = 0)
    {
        if (batchSize is < 1 or > 500) throw new ArgumentOutOfRangeException(nameof(batchSize));
        ArgumentOutOfRangeException.ThrowIfNegative(afterApplicationId);
        // Compare date/time columns to a Vietnam-local cutoff, retaining Hoang's query strategy.
        if (shiftEndedBeforeUtc > DateTime.MaxValue.AddHours(-7)) return [];
        var localCutoff = shiftEndedBeforeUtc.AddHours(7);
        var cutoffDate = DateOnly.FromDateTime(localCutoff);
        var cutoffTime = localCutoff.TimeOfDay;
        // Parameterize 24:00:00: this provider formats a one-day TimeSpan SQL literal as 00:00:00.
        var endOfDay = TimeSpan.FromDays(1);
        return await _dbContext.Applications.AsNoTracking()
            .Where(application => application.Status == ApplicationStatus.Confirmed &&
                application.Id > afterApplicationId && application.JobTimeSlot != null &&
                application.JobTimeSlot.WorkDate != DateOnly.MinValue &&
                application.JobTimeSlot.StartTime >= TimeSpan.Zero &&
                application.JobTimeSlot.EndTime < endOfDay &&
                application.JobTimeSlot.StartTime < application.JobTimeSlot.EndTime &&
                (application.JobTimeSlot.WorkDate < cutoffDate ||
                 (application.JobTimeSlot.WorkDate == cutoffDate && application.JobTimeSlot.EndTime <= cutoffTime)))
            // Keyset continuation lets a scheduler advance past failed candidates within a scan.
            .OrderBy(application => application.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }
}
