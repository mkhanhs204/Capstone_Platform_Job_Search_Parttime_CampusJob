using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.Offers;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Offers.Models;
using CampusJob.Application.Features.Offers.DTOs;
using CampusJob.Application.Features.Reviews;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using Microsoft.EntityFrameworkCore.Storage;
using MySqlConnector;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public partial class ApplicationRepository : IApplicationRepository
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

    // Compatibility entrypoint: all reservation writers now share the same locked snapshot.
    public Task<OfferMutationSnapshot> GetOfferMutationSnapshotAsync(string owner, long selectedId,
        CancellationToken cancellationToken = default)
        => GetSeekerOfferMutationSnapshotAsync(owner, selectedId, cancellationToken);

    private T Refresh<T>(T fresh) where T : class
    {
        var key = _dbContext.Entry(fresh).Metadata.FindPrimaryKey()!;
        var values = key.Properties.Select(property => _dbContext.Entry(fresh).Property(property.Name).CurrentValue).ToArray();
        var tracked = _dbContext.Set<T>().Local.FirstOrDefault(item => key.Properties.Select((property, index) =>
            Equals(_dbContext.Entry(item).Property(property.Name).CurrentValue, values[index])).All(equal => equal));
        if (tracked is null) { _dbContext.Attach(fresh); return fresh; }
        var entry = _dbContext.Entry(tracked);
        entry.CurrentValues.SetValues(fresh); entry.OriginalValues.SetValues(fresh); entry.State = EntityState.Unchanged;
        return tracked;
    }

    public async Task<IReadOnlyList<OfferExpirationCandidateDto>> GetOfferExpirationCandidatesAsync(DateTime nowUtc, int batchSize,
        long afterApplicationId = 0, CancellationToken cancellationToken = default)
    {
        if (batchSize is < 1 or > 500) throw new ArgumentOutOfRangeException(nameof(batchSize));
        ArgumentOutOfRangeException.ThrowIfNegative(afterApplicationId);
        if (nowUtc > DateTime.MaxValue.AddHours(-7)) return [];
        var local = nowUtc.AddHours(7);
        var date = DateOnly.FromDateTime(local);
        var time = local.TimeOfDay;
        var twelveHoursAgo = nowUtc < DateTime.MinValue.AddHours(12) ? DateTime.MinValue : nowUtc.AddHours(-12);
        // Scan potential expiry and malformed metadata; the locked command is authoritative.
        // Keyset paging advances past a poisoned row instead of starving later valid offers.
        return await _dbContext.Applications.AsNoTracking()
            .Where(item => item.Id > afterApplicationId && item.Status == ApplicationStatus.Offered &&
                (!item.OfferedAtUtc.HasValue || !item.OfferExpiresAtUtc.HasValue || item.OfferExpiresAtUtc <= nowUtc ||
                 item.OfferedAtUtc <= twelveHoursAgo ||
                 item.JobTimeSlotId.HasValue && (item.JobTimeSlot.WorkDate < date ||
                     item.JobTimeSlot.WorkDate == date && item.JobTimeSlot.StartTime <= time)))
            .OrderBy(item => item.Id).Take(batchSize)
            .Select(item => new OfferExpirationCandidateDto(item.Id, item.JobSeekerId)).ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OfferReminderScanRow>> GetOfferReminderScanRowsAsync(DateTime nowUtc, DateTime latestDeadlineUtc,
        int batchSize, long afterApplicationId, CancellationToken cancellationToken = default)
    {
        if (batchSize is < 1 or > 500) throw new ArgumentOutOfRangeException(nameof(batchSize));
        ArgumentOutOfRangeException.ThrowIfNegative(afterApplicationId);
        var rows = await _dbContext.Applications.AsNoTracking()
            .Where(item => item.Id > afterApplicationId && item.Status == ApplicationStatus.Offered &&
                item.OfferedAtUtc.HasValue && item.OfferExpiresAtUtc > nowUtc && item.OfferExpiresAtUtc <= latestDeadlineUtc)
            .OrderBy(item => item.Id).Take(batchSize)
            .Select(item => new
            {
                item.Id,
                item.JobSeekerId,
                item.OfferedAtUtc,
                item.OfferExpiresAtUtc,
                Keys = _dbContext.NotificationOutboxes
                    .Where(outbox => outbox.ApplicationId == item.Id && outbox.EventType == "OFFER_REMINDER")
                    .Select(outbox => outbox.EventKey).ToList(),
                Pairs = _dbContext.ShiftPairs
                    .Where(pair => pair.PrimaryApplicationId == item.Id || pair.SecondaryApplicationId == item.Id)
                    .Select(pair => new
                    {
                        IsPrimary = pair.PrimaryApplicationId == item.Id,
                        PrimaryStatus = pair.PrimaryApplication.Status,
                        pair.PrimaryLeaveAtUtc,
                        pair.SecondaryLeaveAtUtc,
                        pair.SecondaryReminderEnabled
                    }).ToList()
            })
            .ToListAsync(cancellationToken);
        // DATETIME của MySQL đọc ra là Unspecified nhưng các cột này lưu UTC.
        return rows.Select(row => new OfferReminderScanRow(row.Id, row.JobSeekerId,
            DateTime.SpecifyKind(row.OfferedAtUtc!.Value, DateTimeKind.Utc),
            DateTime.SpecifyKind(row.OfferExpiresAtUtc!.Value, DateTimeKind.Utc),
            row.Keys,
            row.Pairs.Select(pair => new ReminderPair(pair.IsPrimary, pair.PrimaryStatus,
                Utc(pair.PrimaryLeaveAtUtc), Utc(pair.SecondaryLeaveAtUtc), pair.SecondaryReminderEnabled)).ToArray()))
            .ToArray();
    }

    private static DateTime? Utc(DateTime? value) =>
        value is { } time ? DateTime.SpecifyKind(time, DateTimeKind.Utc) : null;

    public Task<bool> HasOutboxEventAsync(string eventKey, CancellationToken cancellationToken = default) =>
        _dbContext.NotificationOutboxes.AsNoTracking().AnyAsync(outbox => outbox.EventKey == eventKey, cancellationToken);

    public Task<IReadOnlyList<Domain.Entities.Application>> GetBySeekerIdAsync(string seekerId,
        CancellationToken cancellationToken = default)
        => GetSeekerApplicationsAsync(seekerId, cancellationToken);

    public Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetMyApplicationsPagedAsync(
        string jobSeekerId, ApplicationStatus? status, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default)
        => GetMyApplicationsPagedAsync(jobSeekerId, status, pageNumber, pageSize, null, cancellationToken);

    public async Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetMyApplicationsPagedAsync(
        string jobSeekerId, ApplicationStatus? status, int pageNumber, int pageSize, long? jobId,
        CancellationToken cancellationToken = default)
    {
        // History remains available when the posting is hidden or no longer public.
        var query = _dbContext.Applications.AsNoTracking()
            .Where(application => application.JobSeekerId == jobSeekerId);

        if (jobId.HasValue)
            query = query.Where(application => application.JobId == jobId.Value ||
                application.JobId == 0 && application.JobTimeSlot != null && application.JobTimeSlot.JobId == jobId.Value);

        if (status.HasValue)
            query = query.Where(application => application.Status == status.Value);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Include(application => application.Job).ThenInclude(j => j.Recruiter)
            .Include(application => application.JobRecurringShift)
            .Include(application => application.JobTimeSlot)
                .ThenInclude(shift => shift.Job)
                    .ThenInclude(job => job.Recruiter)
                        .ThenInclude(recruiter => recruiter.User)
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
            .Include(application => application.Job)
                .ThenInclude(job => job.Recruiter)
                    .ThenInclude(recruiter => recruiter.User)
            .Include(application => application.Job).ThenInclude(j => j.Recruiter)
            .Include(application => application.JobRecurringShift)
            .Include(application => application.JobTimeSlot)
            .OrderByDescending(application => application.OfferedAtUtc).ThenByDescending(application => application.Id)
            .Skip((pageNumber - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        if (items.Count == 0) return (Array.Empty<OfferInboxEntry>(), count);
        var confirmed = (await GetSeekerApplicationsAsync(jobSeekerId, cancellationToken)).Where(a => a.Status == ApplicationStatus.Confirmed).ToArray();
        var entries = items.Select(a => new OfferInboxEntry(a, confirmed.Any(other => OfferImpactCalculator.SeekerOverlaps(a, other)))).ToArray();
        return (entries, count);
    }

    public Task<Domain.Entities.Application?> GetMyApplicationDetailAsync(long applicationId, string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Applications.AsNoTracking()
            .Include(application => application.Job)
                .ThenInclude(job => job.Recruiter)
            .Include(application => application.Job)
                .ThenInclude(job => job.JobCandidateCriteria)
            .Include(application => application.JobRecurringShift)
            .Include(application => application.JobTimeSlot)
                .ThenInclude(shift => shift!.Job)
                    .ThenInclude(job => job.Recruiter)
            .Include(application => application.JobTimeSlot)
                .ThenInclude(shift => shift!.Job)
                    .ThenInclude(job => job.JobCandidateCriteria)
            .Include(application => application.ApplicationStatusHistories)
            .Include(application => application.ApplicationCriteriaResults)
                .ThenInclude(result => result.Criterion)
            .Include(application => application.AiScreeningTask)
            .AsSplitQuery()
            .SingleOrDefaultAsync(application => application.Id == applicationId && application.JobSeekerId == jobSeekerId,
                cancellationToken);
    }

    public async Task<IReadOnlyList<Domain.Entities.Application>> GetMyOverlappingApplicationsAsync(string owner,
        DateOnly date, TimeSpan start, TimeSpan end, CancellationToken cancellationToken = default)
    {
        var minDate = date == DateOnly.MinValue ? date : date.AddDays(-1);
        var maxDate = date == DateOnly.MaxValue ? date : date.AddDays(1);
        var candidates = await _dbContext.Applications.AsNoTracking().Include(item => item.Job).ThenInclude(job => job.Recruiter)
            .Include(item => item.JobTimeSlot).Where(item => item.JobSeekerId == owner &&
                (item.Status == ApplicationStatus.Pending || item.Status == ApplicationStatus.Offered || item.Status == ApplicationStatus.Confirmed) &&
                item.JobTimeSlot.WorkDate >= minDate && item.JobTimeSlot.WorkDate <= maxDate)
            .OrderBy(item => item.Id).ToListAsync(cancellationToken);
        return candidates.Where(item => CampusJob.Domain.Rules.ShiftTimeRules.DoShiftsOverlap(date, start, end,
            item.JobTimeSlot.WorkDate, item.JobTimeSlot.StartTime, item.JobTimeSlot.EndTime)).ToArray();
    }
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
        await _dbContext.Entry(application).Reference(item => item.JobRecurringShift).LoadAsync(cancellationToken);
        if (alreadyTracked && application.JobTimeSlot is not null)
            await _dbContext.Entry(application.JobTimeSlot).ReloadAsync(cancellationToken);
        if (alreadyTracked && application.JobRecurringShift is not null)
            await _dbContext.Entry(application.JobRecurringShift).ReloadAsync(cancellationToken);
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
        // Update the application only: marking its entire tracked graph modified would also
        // overwrite shared jobs/shifts and invalidate their unrelated concurrency versions.
        _dbContext.Entry(application).State = EntityState.Modified;
        return Task.CompletedTask;
    }

    public async Task<bool> HasAlreadyAppliedAsync(string seekerId, long timeSlotId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .AnyAsync(a => a.JobSeekerId == seekerId && a.JobTimeSlotId == timeSlotId, cancellationToken);
    }

    public async Task<bool> HasConfirmedShiftConflictAsync(string jobSeekerId, DateOnly workDate, TimeSpan startTime, TimeSpan endTime,
        CancellationToken cancellationToken = default)
    {
        var candidates = await GetMyOverlappingApplicationsAsync(jobSeekerId, workDate, startTime, endTime, cancellationToken);
        return candidates.Any(a => a.Status == ApplicationStatus.Confirmed);
    }
    public Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetJobCandidatesPagedAsync(
        long jobId,
        long? jobTimeSlotId,
        ApplicationStatus? status,
        string? keyword,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default,
        long? jobRecurringShiftId = null) =>
        GetJobCandidatesPagedAsync(jobId, jobTimeSlotId, status, keyword, null, false, null, pageNumber, pageSize, cancellationToken, jobRecurringShiftId);

    public Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetJobCandidatesPagedAsync(
        long jobId,
        long? jobTimeSlotId,
        ApplicationStatus? status,
        string? keyword,
        IReadOnlyCollection<long>? matchedCriterionIds,
        bool matchAllCriteria,
        AiScreeningTaskStatus? aiScreeningStatus,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default,
        long? jobRecurringShiftId = null) =>
        GetJobCandidatesPagedAsync(
            jobId, jobTimeSlotId, status, keyword, matchedCriterionIds, matchAllCriteria,
            aiScreeningStatus, pageNumber, pageSize, cancellationToken, jobRecurringShiftId, null);

    public Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetJobCandidatesPagedAsync(
        long jobId,
        long? jobTimeSlotId,
        ApplicationStatus? status,
        string? keyword,
        IReadOnlyCollection<long>? matchedCriterionIds,
        bool matchAllCriteria,
        AiScreeningTaskStatus? aiScreeningStatus,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken,
        long? jobRecurringShiftId,
        IReadOnlyCollection<long>? requiredCriterionIds) =>
        GetJobCandidatesPagedAsync(jobId, jobTimeSlotId, status, keyword, matchedCriterionIds, matchAllCriteria,
            aiScreeningStatus, pageNumber, pageSize, cancellationToken, jobRecurringShiftId, requiredCriterionIds,
            RecruiterCandidateSort.AiScore);

    public Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetJobCandidatesPagedAsync(
        long jobId,
        long? jobTimeSlotId,
        ApplicationStatus? status,
        string? keyword,
        IReadOnlyCollection<long>? matchedCriterionIds,
        bool matchAllCriteria,
        AiScreeningTaskStatus? aiScreeningStatus,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken,
        long? jobRecurringShiftId,
        IReadOnlyCollection<long>? requiredCriterionIds,
        RecruiterCandidateSort sort,
        CandidateScoringSettings? scoringSettings = null) =>
        GetJobCandidatesPagedAsync(jobId, jobTimeSlotId, status, keyword, matchedCriterionIds, matchAllCriteria,
            aiScreeningStatus, pageNumber, pageSize, cancellationToken, jobRecurringShiftId, requiredCriterionIds,
            sort, scoringSettings, []);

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
        CancellationToken cancellationToken,
        long? jobRecurringShiftId,
        IReadOnlyCollection<long>? requiredCriterionIds,
        RecruiterCandidateSort sort,
        CandidateScoringSettings? scoringSettings,
        IReadOnlyCollection<long> generalCriterionIds,
        IReadOnlyCollection<long>? unscoredCriterionIds = null)
    {
        var query = _dbContext.Applications.Where(a => a.JobId == jobId);
        if (jobTimeSlotId.HasValue)
        {
            query = query.Where(a => a.JobTimeSlotId == jobTimeSlotId.Value);
        }
        if (jobRecurringShiftId.HasValue)
        {
            query = query.Where(a => a.JobRecurringShiftId == jobRecurringShiftId.Value);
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
                a.Job.Title.ToLower().Contains(normalizedKeyword) ||
                ((a.Status == ApplicationStatus.Confirmed ||
                  a.Status == ApplicationStatus.Completed ||
                  a.Status == ApplicationStatus.NoShow) &&
                 a.JobSeeker.User.Email.ToLower().Contains(normalizedKeyword)));
        }
        // Loc theo tien trinh AI (PENDING, PROCESSING, COMPLETED, FAILED)
        if (aiScreeningStatus.HasValue)
        {
            if (aiScreeningStatus.Value == AiScreeningTaskStatus.Pending)
            {
                // Job khong co tieu chi sang loc (NOT_REQUIRED) se khong bao gio bi tinh la PENDING
                query = query.Where(a =>
                    a.Job.JobCandidateCriteria.Any() &&
                    a.AiConsentAtUtc != null &&
                    (a.AiScreeningTask == null || a.AiScreeningTask.Status == AiScreeningTaskStatus.Pending));
            }
            else
            {
                query = query.Where(a => a.AiScreeningTask != null && a.AiScreeningTask.Status == aiScreeningStatus.Value);
            }
        }

        var settings = scoringSettings ?? CandidateScoringSettings.Default;
        var passThreshold = settings.GeneralCriterionPassThreshold;
        var results = _dbContext.ApplicationCriteriaResults;
        var classifiedResults = generalCriterionIds.Count == 0
            ? results.Select(result => new { result.ApplicationId, result.CriterionId, result.Criterion, result.MatchStatus })
            : results.Select(result => new
            {
                result.ApplicationId,
                result.CriterionId,
                result.Criterion,
                MatchStatus = generalCriterionIds.Contains(result.CriterionId) &&
                              result.MatchStatus != CriteriaMatchStatus.Unknown && result.MatchPercentage.HasValue
                    ? result.MatchPercentage.Value >= passThreshold ? CriteriaMatchStatus.Match : CriteriaMatchStatus.NoMatch
                    : result.MatchStatus
            });
        var matchedResults = classifiedResults.Where(result => result.MatchStatus == CriteriaMatchStatus.Match);

        // Luon ap dung AND cho danh sach tieu chi bat buoc (*) khi OnlyRequiredCriteriaMatched = true
        if (requiredCriterionIds is { Count: > 0 })
        {
            var distinctRequiredIds = requiredCriterionIds.Distinct().ToList();
            var expectedRequiredCount = distinctRequiredIds.Count;
            query = query.Where(a =>
                matchedResults.Count(cr => cr.ApplicationId == a.Id &&
                    distinctRequiredIds.Contains(cr.CriterionId)) == expectedRequiredCount);
        }

        // Loc theo danh sach tieu chi dat MATCH (AND hoac OR) tren bang application_criteria_results
        if (matchedCriterionIds is { Count: > 0 })
        {
            var distinctCriterionIds = matchedCriterionIds.Distinct().ToList();
            if (matchAllCriteria)
            {
                var expectedMatchCount = distinctCriterionIds.Count;
                query = query.Where(a =>
                    matchedResults.Count(cr => cr.ApplicationId == a.Id &&
                        distinctCriterionIds.Contains(cr.CriterionId)) == expectedMatchCount);
            }
            else
            {
                query = query.Where(a =>
                    matchedResults.Any(cr => cr.ApplicationId == a.Id &&
                        distinctCriterionIds.Contains(cr.CriterionId)));
            }
        }

        var totalCount = await query.CountAsync(cancellationToken);

        HashSet<long> disputedReviewIdsForSort = [];
        if (sort == RecruiterCandidateSort.Rating && totalCount > 0)
        {
            var candidateIdsForSort = await query
                .Select(a => a.JobSeekerId)
                .Distinct()
                .ToListAsync(cancellationToken);

            if (candidateIdsForSort.Count > 0)
            {
                var eligibleReviewIds = await _dbContext.Reviews
                    .AsNoTracking()
                    .Where(r => candidateIdsForSort.Contains(r.JobSeekerId)
                                && !r.IsHidden
                                && (r.Application.Job.IsRemote || r.Application.Job.JobType == JobType.ProjectDeadline))
                    .Select(r => r.Id)
                    .ToListAsync(cancellationToken);

                if (eligibleReviewIds.Count > 0)
                {
                    var targetIdStrings = eligibleReviewIds
                        .Select(id => id.ToString(System.Globalization.CultureInfo.InvariantCulture))
                        .ToList();

                    var activeDisputedTargetIds = await _dbContext.Reports
                        .AsNoTracking()
                        .Where(rep => rep.TargetType == ReportTargetType.Review
                                      && (rep.Status == ReportStatus.Pending || rep.Status == ReportStatus.InReview)
                                      && targetIdStrings.Contains(rep.TargetId))
                        .Select(rep => rep.TargetId)
                        .Distinct()
                        .ToListAsync(cancellationToken);

                    foreach (var rawId in activeDisputedTargetIds)
                    {
                        if (long.TryParse(rawId, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var parsedId) && parsedId > 0)
                        {
                            disputedReviewIdsForSort.Add(parsedId);
                        }
                    }
                }
            }
        }

        // Criteria left to the recruiter take no part in the score, the same as CandidateMatchPercentage.
        var unscoredIds = unscoredCriterionIds?.ToList() ?? [];

        var sortedByPreference = sort switch
        {
            RecruiterCandidateSort.AiScore => query.OrderByDescending(a =>
                a.AiScreeningTask == null || a.AiScreeningTask.Status != AiScreeningTaskStatus.Completed
                    ? null
                : settings.EnforceRequiredCriteria && classifiedResults.Any(r => r.ApplicationId == a.Id &&
                    r.Criterion.JobId == jobId && r.Criterion.IsRequired && !unscoredIds.Contains(r.CriterionId) && r.MatchStatus == CriteriaMatchStatus.NoMatch)
                    ? 0m
                : a.Job.JobCandidateCriteria.Any() &&
                    a.Job.JobCandidateCriteria.Count == a.ApplicationCriteriaResults.Count(r => r.Criterion.JobId == jobId)
                    ? a.ApplicationCriteriaResults
                        .Where(r => r.Criterion.JobId == jobId && !unscoredIds.Contains(r.CriterionId))
                        .Sum(r => (decimal?)(r.MatchPercentage ?? (r.MatchStatus == CriteriaMatchStatus.Match ? 100m : 0m))
                            * (r.Criterion.IsRequired ? settings.RequiredWeight : settings.PreferredWeight))
                        / a.Job.JobCandidateCriteria.Where(c => !unscoredIds.Contains(c.Id)).Sum(c => c.IsRequired
                            ? settings.RequiredWeight
                            : settings.PreferredWeight)
                    : null),
            RecruiterCandidateSort.Rating => disputedReviewIdsForSort.Count > 0
                ? query.OrderByDescending(a => _dbContext.Reviews
                    .Where(r => r.JobSeekerId == a.JobSeekerId
                                && !r.IsHidden
                                && (r.Application.Job.IsRemote || r.Application.Job.JobType == JobType.ProjectDeadline)
                                && !disputedReviewIdsForSort.Contains(r.Id))
                    .Average(r => (double?)r.Rating))
                : query.OrderByDescending(a => _dbContext.Reviews
                    .Where(r => r.JobSeekerId == a.JobSeekerId
                                && !r.IsHidden
                                && (r.Application.Job.IsRemote || r.Application.Job.JobType == JobType.ProjectDeadline))
                    .Average(r => (double?)r.Rating)),
            RecruiterCandidateSort.Completed => query.OrderByDescending(a => _dbContext.Applications
                .Count(other => other.JobSeekerId == a.JobSeekerId && other.Status == ApplicationStatus.Completed)),
            _ => null
        };
        var orderedQuery = sort == RecruiterCandidateSort.Oldest
            ? query.OrderBy(a => a.AppliedAtUtc).ThenBy(a => a.Id)
            : (sortedByPreference?.ThenByDescending(a => a.AppliedAtUtc) ?? query.OrderByDescending(a => a.AppliedAtUtc))
                .ThenByDescending(a => a.Id);

        var items = await orderedQuery
            .AsSplitQuery()
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.User)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.JobSeekerSkills)
                    .ThenInclude(jss => jss.Skill)
            .Include(a => a.JobTimeSlot)
                .ThenInclude(ts => ts.Applications)
            .Include(a => a.JobRecurringShift)
                .ThenInclude(rs => rs.Applications)
            .Include(a => a.AiScreeningTask)
            .Include(a => a.ApplicationCriteriaResults)
            .Include(a => a.Review)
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
        var nowUtc = DateTime.UtcNow;
        var noShowCutoffUtc = CandidateReviewPolicy.GetNoShowRollingCutoffUtc(nowUtc);

        var appStats = await _dbContext.Applications
            .AsNoTracking()
            .Where(a => distinctIds.Contains(a.JobSeekerId) && (a.Status == ApplicationStatus.Completed || (a.Status == ApplicationStatus.NoShow && a.UpdatedAtUtc >= noShowCutoffUtc)))
            .GroupBy(a => a.JobSeekerId)
            .Select(g => new
            {
                JobSeekerId = g.Key,
                CompletedCount = g.Count(x => x.Status == ApplicationStatus.Completed),
                NoShowCount = g.Count(x => x.Status == ApplicationStatus.NoShow)
            })
            .ToDictionaryAsync(x => x.JobSeekerId, cancellationToken);

        var eligibleReviews = await _dbContext.Reviews
            .AsNoTracking()
            .Where(r => distinctIds.Contains(r.JobSeekerId)
                        && !r.IsHidden
                        && (r.Application.Job.IsRemote || r.Application.Job.JobType == JobType.ProjectDeadline))
            .Select(r => new { r.Id, r.JobSeekerId, Rating = (double)r.Rating })
            .ToListAsync(cancellationToken);

        var disputedReviewIds = new HashSet<long>();
        if (eligibleReviews.Count > 0)
        {
            var targetIdStrings = eligibleReviews
                .Select(r => r.Id.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .Distinct()
                .ToList();

            var activeDisputedTargetIds = await _dbContext.Reports
                .AsNoTracking()
                .Where(rep => rep.TargetType == ReportTargetType.Review
                              && (rep.Status == ReportStatus.Pending || rep.Status == ReportStatus.InReview)
                              && targetIdStrings.Contains(rep.TargetId))
                .Select(rep => rep.TargetId)
                .Distinct()
                .ToListAsync(cancellationToken);

            foreach (var rawId in activeDisputedTargetIds)
            {
                if (long.TryParse(rawId, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var parsedId) && parsedId > 0)
                {
                    disputedReviewIds.Add(parsedId);
                }
            }
        }

        var reviewStats = eligibleReviews
            .Where(r => !disputedReviewIds.Contains(r.Id))
            .GroupBy(r => r.JobSeekerId)
            .ToDictionary(
                g => g.Key,
                g => new
                {
                    AverageRating = g.Average(r => r.Rating),
                    TotalReviews = g.Count()
                });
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
            .AsTracking()
            .AsSplitQuery()
            .Include(a => a.Job).ThenInclude(j => j.JobCandidateCriteria)
            .Include(a => a.Job).ThenInclude(j => j.Applications)
            .Include(a => a.JobTimeSlot).ThenInclude(ts => ts.Applications)
            .Include(a => a.JobRecurringShift).ThenInclude(rs => rs.Applications)
            .Include(a => a.JobSeeker).ThenInclude(js => js.User)
            .Include(a => a.JobSeeker).ThenInclude(js => js.JobSeekerSkills).ThenInclude(jss => jss.Skill)
            .Include(a => a.JobSeeker).ThenInclude(js => js.JobSeekerPortfolioMedia)
            .Include(a => a.JobSeeker).ThenInclude(js => js.WorkExperiences).ThenInclude(e => e.Evidence)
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
            .Include(a => a.JobRecurringShift)
                .ThenInclude(rs => rs.Applications)
            .Include(a => a.Job)
                .ThenInclude(j => j.Applications)
            .Include(a => a.Review)
            .FirstOrDefaultAsync(a => a.Id == applicationId && a.JobId == jobId, cancellationToken);
    }

    public async Task AddStatusHistoryAsync(ApplicationStatusHistory history, CancellationToken cancellationToken = default)
    {
        await _dbContext.ApplicationStatusHistories.AddAsync(history, cancellationToken);
    }

    public async Task AddNotificationWithOutboxAsync(Notification notification, NotificationOutbox outbox, CancellationToken cancellationToken = default)
    {
        // Compatibility entry point for existing recruiter/application/offer handlers.
        await new NotificationOutboxRepository(_dbContext).AddAsync(notification, outbox, cancellationToken);
    }

    public async Task<IReadOnlyList<Domain.Entities.Application>> GetCompletedApplicationsPendingReviewReminderAsync(
        DateTime completedBeforeUtc,
        int batchSize = 50,
        CancellationToken cancellationToken = default)
    {
        var windowStartUtc = completedBeforeUtc.AddDays(-CandidateReviewPolicy.SubmissionWindowDays);

        return await _dbContext.Applications
            .AsNoTracking()
            .Include(a => a.Job)
            .Include(a => a.JobTimeSlot)
            .Include(a => a.JobRecurringShift)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.User)
            .Where(a =>
                a.Status == ApplicationStatus.Completed &&
                a.Review == null &&
                (a.Job.IsRemote || a.Job.JobType == JobType.ProjectDeadline) &&
                (!a.CompletedAtUtc.HasValue || (a.CompletedAtUtc.Value <= completedBeforeUtc && a.CompletedAtUtc.Value >= windowStartUtc)) &&
                !_dbContext.NotificationOutboxes.Any(o => o.ApplicationId == a.Id && o.EventType == "POST_JOB_REVIEW_REMINDER")
                && !_dbContext.Notifications.Any(n => n.SourceEventKey == "REVIEW_REMINDER:" + a.Id))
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
        var recurringMaxEndDate = cutoffDate.AddDays(6);
        var nowUtc = shiftEndedBeforeUtc.Add(CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications.ApplicationAutoCompletionPolicy.GracePeriod);
        var eligible = new List<Domain.Entities.Application>(batchSize);
        var cursor = afterApplicationId;

        while (eligible.Count < batchSize)
        {
            var chunk = await _dbContext.Applications.AsNoTracking()
                .Include(application => application.JobRecurringShift)
                .Include(application => application.JobTimeSlot)
                .Where(application => application.Status == ApplicationStatus.Confirmed &&
                    application.Id > cursor &&
                    ((application.JobTimeSlot != null &&
                      application.JobTimeSlot.WorkDate != DateOnly.MinValue &&
                      application.JobTimeSlot.StartTime >= TimeSpan.Zero &&
                      application.JobTimeSlot.StartTime < endOfDay && application.JobTimeSlot.EndTime >= TimeSpan.Zero &&
                      application.JobTimeSlot.EndTime <= endOfDay && application.JobTimeSlot.StartTime != application.JobTimeSlot.EndTime &&
                      (application.JobTimeSlot.WorkDate.AddDays(application.JobTimeSlot.EndTime < application.JobTimeSlot.StartTime ? 1 : 0) < cutoffDate ||
                       (application.JobTimeSlot.WorkDate.AddDays(application.JobTimeSlot.EndTime < application.JobTimeSlot.StartTime ? 1 : 0) == cutoffDate && application.JobTimeSlot.EndTime <= cutoffTime)))
                     ||
                     (application.JobRecurringShift != null &&
                      application.JobRecurringShift.EndDate <= recurringMaxEndDate)
                     ||
                     (application.JobTimeSlot == null &&
                      application.JobRecurringShift == null &&
                      _dbContext.Jobs.Any(job =>
                          job.Id == application.JobId &&
                          job.JobType == JobType.ProjectDeadline &&
                          job.Deadline != null &&
                          job.Deadline <= shiftEndedBeforeUtc))))
                // Keyset continuation lets a scheduler advance past failed candidates within a scan.
                .OrderBy(application => application.Id)
                .Take(batchSize)
                .ToListAsync(cancellationToken);

            if (chunk.Count == 0)
                break;

            foreach (var candidate in chunk)
            {
                cursor = candidate.Id;
                if (candidate.JobTimeSlot != null ||
                    candidate.JobRecurringShift == null ||
                    CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications.ApplicationAutoCompletionPolicy.IsEligible(candidate, nowUtc))
                {
                    eligible.Add(candidate);
                    if (eligible.Count == batchSize)
                        break;
                }
            }

            if (chunk.Count < batchSize)
                break;
        }

        return eligible;
    }

    public async Task<IReadOnlyList<AiScreeningTask>> ClaimEligibleAiScreeningTasksAsync(string workerId, DateTime nowUtc, TimeSpan leaseDuration, int batchSize = 10, CancellationToken cancellationToken = default)
    {
        var eligibleTasks = await _dbContext.AiScreeningTasks
            .Where(t => t.Application.AiConsentAtUtc != null)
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
            .Include(a => a.Job)
                .ThenInclude(j => j.Category)
            .Include(a => a.JobTimeSlot)
            .Include(a => a.JobRecurringShift)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.User)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.JobSeekerCv)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.JobSeekerSkills)
                    .ThenInclude(jss => jss.Skill)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.JobSeekerPortfolioMedia)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.WorkExperiences)
                    .ThenInclude(we => we.Evidence)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.JobSeekerSchedules)
                    .ThenInclude(s => s.JobSeekerBusySlots)
                        .ThenInclude(bs => bs.TimeSlot)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.JobSeekerSpecificBusyDates)
                    .ThenInclude(sbd => sbd.TimeSlot)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.JobSeekerPreference)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.JobSeekerPreferredCategories)
                    .ThenInclude(pc => pc.Category)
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
                existing.MatchPercentage = incoming.MatchPercentage;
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
                    MatchPercentage = incoming.MatchPercentage,
                    AiReason = sanitizedReason,
                    EvaluatedAtUtc = incoming.EvaluatedAtUtc
                }, cancellationToken);
            }
        }
    }
}
