using System.Globalization;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using CampusJob.Domain.Rules;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class JobRepository : IJobRepository
{
    public async Task<Job?> GetForApplicationUpdateAsync(long id, CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null) throw new InvalidOperationException("Application target reads require a transaction.");
        var rows = await _dbContext.Jobs.FromSqlInterpolated($"SELECT * FROM jobs WHERE id = {id} FOR UPDATE").AsTracking().ToListAsync(cancellationToken);
        var job = rows.SingleOrDefault();
        if (job is null) return null;
        await _dbContext.Entry(job).ReloadAsync(cancellationToken);
        await _dbContext.Entry(job).Collection(j => j.JobTimeSlots).Query().Include(s => s.Applications).LoadAsync(cancellationToken);
        await _dbContext.Entry(job).Collection(j => j.RecurringShifts).Query().Include(s => s.Applications).LoadAsync(cancellationToken);
        await _dbContext.Entry(job).Collection(j => j.Applications).LoadAsync(cancellationToken);
        await _dbContext.Entry(job).Collection(j => j.JobCandidateCriteria).LoadAsync(cancellationToken);
        return job;
    }
    public async Task ValidateShiftChangesForUpdateAsync(Job job, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null) throw new InvalidOperationException("Shift changes require an active transaction.");
        // Offer snapshots take the parent before its schedules. Use the same order here;
        // do not refresh the tracked job, which contains the recruiter's requested edits.
        var parent = await _dbContext.Jobs.FromSqlInterpolated($"SELECT * FROM jobs WHERE id = {job.Id} FOR UPDATE")
            .AsNoTracking().ToListAsync(cancellationToken);
        if (parent.Count == 0) throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.JobNotFound);
        var recurringRows = await _dbContext.JobRecurringShifts.AsNoTracking().Where(r => r.JobId == job.Id).ToArrayAsync(cancellationToken);
        foreach (var current in recurringRows)
        {
            var requested = job.RecurringShifts.SingleOrDefault(r => r.Id == current.Id);
            var applications = _dbContext.Applications.AsNoTracking().Where(a => a.JobRecurringShiftId == current.Id);
            var any = await applications.AnyAsync(cancellationToken);
            if (requested is null && any) throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.AppliedShiftCannotBeDeleted);
            if (requested is null) continue;
            if (any && (requested.StartDate != current.StartDate || requested.EndDate != current.EndDate || requested.StartTime != current.StartTime || requested.EndTime != current.EndTime || requested.DaysOfWeek != current.DaysOfWeek))
                throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.AppliedShiftTimeCannotBeChanged);
            var used = await applications.CountAsync(a => a.Status == ApplicationStatus.Confirmed || a.Status == ApplicationStatus.Completed || a.Status == ApplicationStatus.Offered && (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc > nowUtc), cancellationToken);
            if (requested.Vacancies < used) throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.ShiftVacanciesBelowReservedCount);
        }
        if (job.JobType == JobType.ProjectDeadline)
        {
            var used = await _dbContext.Applications.CountAsync(a => a.JobId == job.Id &&
                (a.Status == ApplicationStatus.Confirmed || a.Status == ApplicationStatus.Completed || a.Status == ApplicationStatus.Offered && (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc > nowUtc)), cancellationToken);
            if (job.Vacancies < used) throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.ShiftVacanciesBelowReservedCount);
        }
        var ids = await _dbContext.JobTimeSlots.AsNoTracking().Where(shift => shift.JobId == job.Id).Select(shift => shift.Id)
            .OrderBy(id => id).ToArrayAsync(cancellationToken);
        foreach (var id in ids)
        {
            var current = (await _dbContext.JobTimeSlots.FromSqlInterpolated($"SELECT * FROM job_time_slots WHERE id = {id} FOR UPDATE")
                .AsNoTracking().ToListAsync(cancellationToken)).Single();
            var requested = job.JobTimeSlots.SingleOrDefault(shift => shift.Id == id);
            var applications = _dbContext.Applications.AsNoTracking().Where(item => item.JobTimeSlotId == id);
            var any = await applications.AnyAsync(cancellationToken);
            if (requested is null && any) throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.AppliedShiftCannotBeDeleted);
            if (requested is null) continue;
            if (any && (requested.WorkDate != current.WorkDate || requested.StartTime != current.StartTime || requested.EndTime != current.EndTime))
                throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.AppliedShiftTimeCannotBeChanged);
            var used = await applications.CountAsync(item => item.Status == ApplicationStatus.Confirmed || item.Status == ApplicationStatus.Completed ||
                item.Status == ApplicationStatus.Offered && (!item.OfferExpiresAtUtc.HasValue || item.OfferExpiresAtUtc > nowUtc), cancellationToken);
            if (requested.Vacancies < used) throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.ShiftVacanciesBelowReservedCount);
        }
    }
    private readonly CampusJobDbContext _dbContext;

    public JobRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Jobs
            .Include(j => j.Recruiter)
            .Include(j => j.JobTimeSlots)
            .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
    }

    public async Task<Job?> GetJobDetailAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Jobs
            .AsNoTracking()
            .Include(j => j.Category)
            .Include(j => j.Recruiter)
                .ThenInclude(r => r.User)
            .Include(j => j.RecurringShifts).ThenInclude(r=>r.Applications)
            .Include(j => j.Applications)
            .Include(j => j.JobTimeSlots)
                .ThenInclude(s => s.Applications)
            .Include(j => j.RecurringShifts).ThenInclude(r => r.Applications)
            .Include(j => j.Applications)
            .Include(j => j.JobCandidateCriteria)
            .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
    }

    public Task<IReadOnlyList<Job>> GetFeaturedJobsAsync(int limit = 6, CancellationToken cancellationToken = default)
        => GetFeaturedJobsAsync(limit, maxJobsPerRecruiter: 2, cancellationToken);

    public async Task<IReadOnlyList<Job>> GetFeaturedJobsAsync(
        int limit,
        int maxJobsPerRecruiter,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var effectiveMaxPerRecruiter = maxJobsPerRecruiter <= 0 ? int.MaxValue : maxJobsPerRecruiter;
        var candidateLimit = Math.Max(limit, limit * 4);

        var candidates = await _dbContext.Jobs
            .AsNoTracking()
            .Include(j => j.Category)
            .Include(j => j.Recruiter)
                .ThenInclude(r => r.User)
            .Include(j => j.JobTimeSlots)
                .ThenInclude(s => s.Applications)
            .Where(j => j.Status == JobStatus.Open
                     && !j.IsHidden
                     && (j.ExpiredAtUtc == null || j.ExpiredAtUtc > now))
            .Where(JobPublicationRules.ModerationApproved)
            .OrderByDescending(j => j.FeaturedScore)
            .ThenByDescending(j => j.CreatedAtUtc)
            .Take(candidateLimit)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        var perRecruiter = new Dictionary<string, int>(StringComparer.Ordinal);
        var result = new List<Job>(limit);
        foreach (var job in candidates)
        {
            perRecruiter.TryGetValue(job.RecruiterId, out var count);
            if (count >= effectiveMaxPerRecruiter)
            {
                continue;
            }

            perRecruiter[job.RecruiterId] = count + 1;
            result.Add(job);
            if (result.Count == limit)
            {
                break;
            }
        }

        return result;
    }

    public async Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Categories
            .AsNoTracking()
            .Include(c => c.Jobs).ThenInclude(j=>j.RecurringShifts).ThenInclude(r=>r.Applications)
            .Include(c => c.Jobs).ThenInclude(j=>j.Applications)
            .Include(c => c.Jobs)
                .ThenInclude(j => j.JobTimeSlots)
                    .ThenInclude(s => s.Applications)
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> IsJobSavedBySeekerAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.SavedJobs
            .AsNoTracking()
            .AnyAsync(s => s.JobId == jobId && s.JobSeekerId == jobSeekerId, cancellationToken);
    }

    public async Task<bool> HasSeekerAppliedAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .AsNoTracking()
            .AnyAsync(a => a.JobId == jobId && a.JobSeekerId == jobSeekerId, cancellationToken);
    }

    public async Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(nowUtc);

        return await _dbContext.Jobs
            .AsNoTracking()
            .AsSplitQuery()
            .Include(j => j.Category)
            .Include(j => j.Recruiter)
                .ThenInclude(r => r.User)
            .Include(j => j.JobTimeSlots)
                .ThenInclude(ts => ts.Applications)
            .Include(j => j.RecurringShifts)
                .ThenInclude(rs => rs.Applications)
            .Include(j => j.Applications)
            .Where(j =>
                //  Trạng thái đang mở
                j.Status == JobStatus.Open &&
                // Tin không bị nhà tuyển dụng hoặc admin ẩn đi
                !j.IsHidden &&
                //  Kiểm duyệt nội dung phải ở trạng thái APPROVED
                j.AiModerationStatus == JobAiModerationStatus.Approved &&
                (j.ManagerModerationStatus == JobManagerModerationStatus.Approved ||
                 j.ManagerModerationStatus == JobManagerModerationStatus.NotRequired) &&
                // Tin chưa hết hạn (nếu có đặt ngày hết hạn)
                (j.ExpiredAtUtc == null || j.ExpiredAtUtc > nowUtc) &&
                (
                    // 1. SPECIFIC_SHIFT: Tồn tại ít nhất 1 ca làm tương lai còn chỗ trống
                    (j.JobType == JobType.SpecificShift && j.JobTimeSlots.Any(ts =>
                        ts.WorkDate >= today && // Ca làm từ hôm nay trở đi
                        ts.Vacancies > ts.Applications.Count(a =>
                            a.Status == ApplicationStatus.Confirmed || // Ứng viên đã được xác nhận đi làm
                            (a.Status == ApplicationStatus.Offered && a.OfferExpiresAtUtc > nowUtc) // Hoặc đang giữ chỗ offer chưa hết hạn
                        )
                    )) ||
                    // 2. RECURRING_PARTTIME: Tồn tại ít nhất 1 nhóm ca còn hạn và còn chỗ trống
                    (j.JobType == JobType.RecurringParttime && j.RecurringShifts.Any(rs =>
                        rs.EndDate >= today &&
                        rs.Vacancies > rs.Applications.Count(a =>
                            a.Status == ApplicationStatus.Confirmed ||
                            (a.Status == ApplicationStatus.Offered && a.OfferExpiresAtUtc > nowUtc)
                        )
                    )) ||
                    // 3. PROJECT_DEADLINE: Chưa qua deadline (nếu có) và còn chỉ tiêu
                    (j.JobType == JobType.ProjectDeadline &&
                        (!j.Deadline.HasValue || j.Deadline.Value > nowUtc) &&
                        j.Vacancies > j.Applications.Count(a =>
                            a.Status == ApplicationStatus.Confirmed ||
                            (a.Status == ApplicationStatus.Offered && a.OfferExpiresAtUtc > nowUtc)
                        )
                    )
                )
            )
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Jobs
            .Where(j => j.RecruiterId == recruiterId)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Job job, CancellationToken cancellationToken = default)
    {
        await _dbContext.Jobs.AddAsync(job, cancellationToken);
    }

    public Task UpdateAsync(Job job, CancellationToken cancellationToken = default)
    {
        _dbContext.Jobs.Update(job);
        return Task.CompletedTask;
    }

    public async Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Categories.AnyAsync(c => c.Id == categoryId, cancellationToken);
    }

    public Task<(IReadOnlyList<Job> Items, int TotalCount)> GetRecruiterJobsPagedAsync(string recruiterId, string? keyword, JobStatus? status, bool? isHidden, JobAiModerationStatus? aiModerationStatus, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
        => GetRecruiterJobsPagedAsync(recruiterId, keyword, status, isHidden, aiModerationStatus, null, false, pageNumber, pageSize, cancellationToken);

    public async Task<(IReadOnlyList<Job> Items, int TotalCount)> GetRecruiterJobsPagedAsync(string recruiterId, string? keyword, JobStatus? status, bool? isHidden, JobAiModerationStatus? aiModerationStatus, RecruiterJobModerationFilter? moderationFilter, bool publicOnly, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Jobs
            .AsNoTracking()
            .Include(j => j.Category)
            .Include(j => j.JobTimeSlots)
            .Include(j => j.RecurringShifts)
            .Include(j => j.Applications)
            .Where(j => j.RecruiterId == recruiterId);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var normalizedKeyword = keyword.Trim();
            query = query.Where(j => j.Title.Contains(normalizedKeyword));
        }

        if (status.HasValue)
        {
            query = query.Where(j => j.Status == status.Value);
        }

        if (isHidden.HasValue)
        {
            query = query.Where(j => j.IsHidden == isHidden.Value);
        }

        if (aiModerationStatus.HasValue)
        {
            query = query.Where(j => j.AiModerationStatus == aiModerationStatus.Value);
        }

        if (publicOnly)
        {
            var nowUtc = DateTime.UtcNow;
            query = query.Where(j => j.Status == JobStatus.Open && !j.IsHidden
                && (!j.ExpiredAtUtc.HasValue || j.ExpiredAtUtc > nowUtc))
                .Where(JobPublicationRules.ModerationApproved);
        }

        query = moderationFilter switch
        {
            RecruiterJobModerationFilter.Pending => query.Where(j =>
                j.ManagerModerationStatus == JobManagerModerationStatus.Pending
                || (j.AiModerationStatus == JobAiModerationStatus.Pending
                    && j.ManagerModerationStatus == JobManagerModerationStatus.NotRequired)),
            RecruiterJobModerationFilter.Approved => query.Where(JobPublicationRules.ModerationApproved),
            RecruiterJobModerationFilter.ChangesRequested => query.Where(j =>
                j.ManagerModerationStatus == JobManagerModerationStatus.ChangesRequested),
            RecruiterJobModerationFilter.Rejected => query.Where(j =>
                j.ManagerModerationStatus == JobManagerModerationStatus.Rejected
                || j.AiModerationStatus == JobAiModerationStatus.Rejected),
            _ => query
        };

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query.OrderByDescending(j => j.CreatedAtUtc)
            .ThenByDescending(j => j.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, totalCount);
    }

    public async Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Jobs
            .Include(j => j.Category)
            .Include(j => j.JobTimeSlots)
            .ThenInclude(s => s.Applications)
            .Include(j => j.RecurringShifts)
            .ThenInclude(rs => rs.Applications)
            .Include(j => j.JobCandidateCriteria)
            .Include(j => j.Applications)
            .ThenInclude(a => a.ApplicationCriteriaResults)
            .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var vietnamNow = VietnamTimeHelper.ToVietnamTime(nowUtc);
        var todayDate = DateOnly.FromDateTime(vietnamNow);
        var yesterdayDate = todayDate.AddDays(-1);
        var currentTime = vietnamNow.TimeOfDay;
        // The last selected weekday can fall up to six days before EndDate.
        var latestRecurringEndDate = todayDate.AddDays(6);
        // Lay cac tin OPEN ma da qua han:
        // 1. Qua han chung ExpiredAtUtc (neu co)
        // 2. SPECIFIC_SHIFT: Co ca lam viec va tat ca cac ca lam viec deu da ket thuc
        // 3. RECURRING_PARTTIME: Tat ca buoi lam cuoi cung da ket thuc
        // 4. PROJECT_DEADLINE: Co deadline va deadline da qua nowUtc
        var candidates = await _dbContext.Jobs
            .Include(j => j.RecurringShifts)
            .Where(j => j.Status == JobStatus.Open &&
                ((j.ExpiredAtUtc.HasValue && j.ExpiredAtUtc.Value <= nowUtc) ||
                 (j.JobType == JobType.SpecificShift && j.JobTimeSlots.Any() && j.JobTimeSlots.All(s =>
                     s.StartTime < s.EndTime
                         ? (s.WorkDate < todayDate || (s.WorkDate == todayDate && s.EndTime <= currentTime))
                         : (s.WorkDate < yesterdayDate || (s.WorkDate == yesterdayDate && s.EndTime <= currentTime)))) ||
                 (j.JobType == JobType.RecurringParttime && j.RecurringShifts.Any() && j.RecurringShifts.All(r =>
                     r.EndDate <= latestRecurringEndDate)) ||
                 (j.JobType == JobType.ProjectDeadline && j.Deadline.HasValue && j.Deadline.Value <= nowUtc)))
            .ToListAsync(cancellationToken);

        return candidates.Where(job => job.JobType != JobType.RecurringParttime
            || job.ExpiredAtUtc <= nowUtc
            || job.RecurringShifts.All(shift => VietnamTimeHelper.GetRecurringShiftWindowUtc(shift) is { } window
                && window.EndUtc <= nowUtc)).ToList();
    }

    public async Task<IReadOnlyList<Job>> SearchActiveJobsAsync(JobSearchCriteriaDto criteria, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        // Public jobs must be open, visible, unexpired, and approved by moderation.
        // A manager may approve a job flagged by AI.
        var jobsQuery = _dbContext.Jobs.AsNoTracking().Include(j => j.Category)
                                                      .Include(j => j.Recruiter)
                                                        .ThenInclude(r => r.User)
                                                      .Include(j => j.JobTimeSlots)
                                                        .ThenInclude(s => s.Applications)
                                                      .Where(j => j.Status == JobStatus.Open
                                                      && !j.IsHidden
                                                      && (j.ExpiredAtUtc == null || j.ExpiredAtUtc > now));
        jobsQuery = jobsQuery.Where(JobPublicationRules.ModerationApproved);

        if (!string.IsNullOrWhiteSpace(criteria.Keyword))
        {
            var kw = criteria.Keyword.Trim().ToLower();
            jobsQuery = jobsQuery.Where(j => j.Title.ToLower().Contains(kw) ||
                                             j.Description.ToLower().Contains(kw) ||
                                             j.Address.ToLower().Contains(kw) ||
                                             j.Recruiter.CompanyName.ToLower().Contains(kw));
        }
        if (criteria.CategoryIds != null && criteria.CategoryIds.Count > 0)
        {
            jobsQuery = jobsQuery.Where(j => criteria.CategoryIds.Contains(j.CategoryId));
        }
        else if (criteria.CategoryId.HasValue && criteria.CategoryId.Value > 0)
        {
            jobsQuery = jobsQuery.Where(j => j.CategoryId == criteria.CategoryId.Value);
        }

        if (criteria.MinSalary.HasValue && criteria.MinSalary.Value > 0)
        {
            jobsQuery = jobsQuery.Where(j => j.Salary >= criteria.MinSalary.Value);
        }

        if (criteria.MaxSalary.HasValue && criteria.MaxSalary.Value > 0)
        {
            jobsQuery = jobsQuery.Where(j => j.Salary <= criteria.MaxSalary.Value);
        }

        if (criteria.Urgent.HasValue)
        {
            jobsQuery = jobsQuery.Where(j => j.Urgent == criteria.Urgent.Value);
        }

        if (criteria.JobType.HasValue) jobsQuery = jobsQuery.Where(j=>j.JobType == criteria.JobType.Value);
        if (criteria.IsRemote.HasValue) jobsQuery = jobsQuery.Where(j=>j.IsRemote == criteria.IsRemote.Value);
        if (criteria.WorkDate.HasValue || criteria.StartTime.HasValue || criteria.EndTime.HasValue)
        {
            jobsQuery = jobsQuery.Where(j => j.JobTimeSlots.Any(s =>
                (!criteria.WorkDate.HasValue || s.WorkDate == criteria.WorkDate.Value) &&
                (!criteria.StartTime.HasValue || s.StartTime >= criteria.StartTime.Value) &&
                (!criteria.EndTime.HasValue || s.EndTime <= criteria.EndTime.Value)));
        }
        return await jobsQuery.ToListAsync(cancellationToken);
    }

    public async Task<HashSet<long>> GetSavedJobIdsBySeekerAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        var ids = await _dbContext.SavedJobs
            .AsNoTracking()
            .Where(s => s.JobSeekerId == jobSeekerId)
            .Select(s => s.JobId)
            .ToListAsync(cancellationToken);
        return ids.ToHashSet();
    }

    public async Task<IReadOnlyList<FeaturedScoreInputDto>> GetFeaturedScoreInputsAsync(
        DateTime nowUtc,
        long afterId,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(nowUtc);
        var jobRows = await _dbContext.Jobs
            .AsNoTracking()
            .Where(j => j.Id > afterId
                     && j.Status == JobStatus.Open
                     && !j.IsHidden
                     && (j.ExpiredAtUtc == null || j.ExpiredAtUtc > nowUtc))
            .Where(JobPublicationRules.ModerationApproved)
            .OrderBy(j => j.Id)
            .Take(batchSize)
            .Select(j => new
            {
                j.Id,
                j.Urgent,
                j.CreatedAtUtc,
                ValidApplicationCount = j.Applications.Count(a =>
                    a.Status != ApplicationStatus.Withdrawn &&
                    a.Status != ApplicationStatus.CancelledConflict),
                SaveCount = j.SavedJobs.Count(),
                j.ViewCount,
                HasAvailableShift = j.JobTimeSlots.Any(s =>
                    s.WorkDate >= today &&
                    s.Vacancies > s.Applications.Count(a =>
                        a.Status == ApplicationStatus.Confirmed ||
                        (a.Status == ApplicationStatus.Offered && a.OfferExpiresAtUtc > nowUtc))),
                RecruiterIsVerified = j.Recruiter.IsVerified
            })
            .ToListAsync(cancellationToken);

        if (jobRows.Count == 0)
        {
            return Array.Empty<FeaturedScoreInputDto>();
        }

        var targetIds = jobRows.Select(x => x.Id.ToString(CultureInfo.InvariantCulture)).ToList();
        var reportCounts = await _dbContext.Reports
            .AsNoTracking()
            .Where(r => r.TargetType == ReportTargetType.Job
                     && targetIds.Contains(r.TargetId)
                     && (r.Status == ReportStatus.Accepted
                      || r.Status == ReportStatus.Pending
                      || r.Status == ReportStatus.InReview))
            .GroupBy(r => r.TargetId)
            .Select(g => new
            {
                TargetId = g.Key,
                ConfirmedCount = g.Count(r => r.Status == ReportStatus.Accepted),
                PendingCount = g.Count(r => r.Status == ReportStatus.Pending || r.Status == ReportStatus.InReview)
            })
            .ToDictionaryAsync(x => x.TargetId, cancellationToken);

        var results = new List<FeaturedScoreInputDto>(jobRows.Count);
        foreach (var row in jobRows)
        {
            var key = row.Id.ToString(CultureInfo.InvariantCulture);
            reportCounts.TryGetValue(key, out var reports);
            results.Add(new FeaturedScoreInputDto(
                row.Id,
                row.Urgent,
                row.CreatedAtUtc,
                row.ValidApplicationCount,
                row.SaveCount,
                row.ViewCount,
                row.HasAvailableShift,
                row.RecruiterIsVerified,
                reports?.ConfirmedCount ?? 0,
                reports?.PendingCount ?? 0));
        }

        return results;
    }

    public async Task UpdateFeaturedScoresAsync(
        IReadOnlyDictionary<long, double> scores,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        if (!_dbContext.Database.IsRelational())
        {
            var ids = scores.Keys.ToHashSet();
            var jobs = await _dbContext.Jobs.Where(j => ids.Contains(j.Id)).ToListAsync(cancellationToken);
            foreach (var job in jobs)
            {
                job.FeaturedScore = scores[job.Id];
                job.FeaturedScoreUpdatedAtUtc = nowUtc;
            }
            await _dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        foreach (var (jobId, score) in scores)
        {
            await _dbContext.Jobs
                .Where(j => j.Id == jobId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(j => j.FeaturedScore, score)
                    .SetProperty(j => j.FeaturedScoreUpdatedAtUtc, nowUtc), cancellationToken);
        }
    }

    public async Task<int> ResetIneligibleFeaturedScoresAsync(
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
        => _dbContext.Database.IsRelational()
            ? await _dbContext.Jobs
            .Where(j => j.FeaturedScore != 0
                     && (j.Status != JobStatus.Open
                      || j.IsHidden
                      || (j.ExpiredAtUtc != null && j.ExpiredAtUtc <= nowUtc)))
                .ExecuteUpdateAsync(s => s.SetProperty(j => j.FeaturedScore, 0d), cancellationToken)
            : await ResetIneligibleFeaturedScoresInMemoryAsync(nowUtc, cancellationToken);

    private async Task<int> ResetIneligibleFeaturedScoresInMemoryAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var jobs = await _dbContext.Jobs
            .Where(j => j.FeaturedScore != 0
                     && (j.Status != JobStatus.Open
                      || j.IsHidden
                      || (j.ExpiredAtUtc != null && j.ExpiredAtUtc <= nowUtc)))
            .ToListAsync(cancellationToken);
        foreach (var job in jobs)
        {
            job.FeaturedScore = 0d;
        }
        await _dbContext.SaveChangesAsync(cancellationToken);
        return jobs.Count;
    }

    public async Task IncrementViewCountAsync(long jobId, CancellationToken cancellationToken = default)
    {
        if (!_dbContext.Database.IsRelational())
        {
            await IncrementViewCountInMemoryAsync(jobId, cancellationToken);
            return;
        }
        await _dbContext.Jobs
            .Where(j => j.Id == jobId)
            .ExecuteUpdateAsync(s => s.SetProperty(j => j.ViewCount, j => j.ViewCount + 1), cancellationToken);
    }

    private async Task<int> IncrementViewCountInMemoryAsync(long jobId, CancellationToken cancellationToken)
    {
        var job = await _dbContext.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken);
        if (job is null) return 0;
        job.ViewCount += 1;
        return await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
