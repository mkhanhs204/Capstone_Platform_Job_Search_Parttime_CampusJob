using System.Globalization;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using CampusJob.Domain.Rules;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;
using CampusJob.Infrastructure.Common;
using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class JobRepository : IJobRepository
{
    public async Task<bool> HasActiveOffersForJobForUpdateAsync(long jobId, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Active offer checks require an active transaction.");

        await _dbContext.Jobs
            .FromSqlInterpolated($"SELECT * FROM jobs WHERE id = {jobId} FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return await _dbContext.Applications.AsNoTracking()
            .AnyAsync(a => a.JobId == jobId
                && a.Status == ApplicationStatus.Offered
                && (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc > nowUtc), cancellationToken);
    }

    public async Task<bool> HasApplicationsForJobForUpdateAsync(long jobId, CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.IsRelational())
        {
            if (_dbContext.Database.CurrentTransaction is null)
                throw new InvalidOperationException("Application lock checks require an active transaction.");

            await _dbContext.Jobs
                .FromSqlInterpolated($"SELECT * FROM jobs WHERE id = {jobId} FOR UPDATE")
                .AsNoTracking()
                .ToListAsync(cancellationToken);
        }

        return await _dbContext.Applications.AsNoTracking()
            .AnyAsync(a => a.JobId == jobId, cancellationToken);
    }

    public async Task ValidateShiftChangesForUpdateAsync(Job job, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null) throw new InvalidOperationException("Shift changes require an active transaction.");
        // Offer snapshots take the parent before its schedules. Use the same order here;
        // do not refresh the tracked job, which contains the recruiter's requested edits.
        var parent = await _dbContext.Jobs.FromSqlInterpolated($"SELECT * FROM jobs WHERE id = {job.Id} FOR UPDATE")
            .AsNoTracking().ToListAsync(cancellationToken);
        if (parent.Count == 0) throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.JobNotFound);
        // A request can wait for moderation or another writer. Re-evaluate live reservations only
        // after obtaining the same parent lock used by send/confirm/expire offer transactions.
        nowUtc = _clock.UtcNow;
        if (job.JobType == JobType.ProjectDeadline)
        {
            var errors = new Dictionary<string, string[]>();
            JobPostingValidationRules.ValidateProjectDeadlineTimes(job.ExpiredAtUtc, job.Deadline, nowUtc, errors);
            if (errors.Count > 0)
                throw new ValidationException(errors);

            var offered = await _dbContext.Applications.AsNoTracking()
                .Where(a => a.JobId == job.Id && a.Status == ApplicationStatus.Offered)
                .Select(a => new ProjectOfferDeadlineTerms(a.OfferedAtUtc, a.OfferExpiresAtUtc))
                .ToArrayAsync(cancellationToken);
            ProjectOfferDeadlineEditPolicy.Validate(parent[0].ExpiredAtUtc, parent[0].Deadline,
                job.ExpiredAtUtc, job.Deadline, offered, nowUtc);
        }
        else if (job.ExpiredAtUtc is { } expiration)
        {
            var expiredAt = DateTime.SpecifyKind(expiration, DateTimeKind.Utc);
            var conflictsWithOffer = await _dbContext.Applications.AsNoTracking().AnyAsync(a =>
                a.JobId == job.Id && a.Status == ApplicationStatus.Offered &&
                (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc > nowUtc) &&
                (expiredAt <= nowUtc || a.OfferExpiresAtUtc > expiredAt), cancellationToken);
            if (conflictsWithOffer)
                throw new AppException(ErrorCode.JobDeadlineCannotPrecedeActiveOffers);
        }
        var recurringRows = await _dbContext.JobRecurringShifts.AsNoTracking().Where(r => r.JobId == job.Id).ToArrayAsync(cancellationToken);
        if (recurringRows.Length > 0)
        {
            var recurringStats = await _dbContext.Applications.AsNoTracking()
                .Where(a => a.JobId == job.Id && a.JobRecurringShiftId != null)
                .GroupBy(a => a.JobRecurringShiftId!.Value)
                .Select(g => new
                {
                    Id = g.Key,
                    Total = g.Count(),
                    Used = g.Count(a => a.Status == ApplicationStatus.Confirmed
                        || a.Status == ApplicationStatus.Completed
                        || (a.Status == ApplicationStatus.Offered && (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc > nowUtc)))
                })
                .ToDictionaryAsync(x => x.Id, cancellationToken);

            foreach (var current in recurringRows)
            {
                var requested = job.RecurringShifts.SingleOrDefault(r => r.Id == current.Id);
                recurringStats.TryGetValue(current.Id, out var stats);
                var any = (stats?.Total ?? 0) > 0;
                if (requested is null && any) throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.AppliedShiftCannotBeDeleted);
                if (requested is null) continue;
                if (any && (requested.StartDate != current.StartDate
                    || requested.EndDate != current.EndDate
                    || requested.StartTime != current.StartTime
                    || requested.EndTime != current.EndTime
                    || CampusJob.Application.Features.Jobs.JobPostingValidationRules.NormalizeRecurringDays(requested.DaysOfWeek)
                        != CampusJob.Application.Features.Jobs.JobPostingValidationRules.NormalizeRecurringDays(current.DaysOfWeek)))
                {
                    throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.AppliedShiftTimeCannotBeChanged);
                }
                if (requested.Vacancies < (stats?.Used ?? 0)) throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.ShiftVacanciesBelowReservedCount);
            }
        }
        if (job.JobType == JobType.ProjectDeadline)
        {
            var used = await _dbContext.Applications.CountAsync(a => a.JobId == job.Id &&
                (a.Status == ApplicationStatus.Confirmed || a.Status == ApplicationStatus.Completed || a.Status == ApplicationStatus.Offered && (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc > nowUtc)), cancellationToken);
            if (job.Vacancies < used) throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.ShiftVacanciesBelowReservedCount);
        }
        var ids = await _dbContext.JobTimeSlots.AsNoTracking().Where(shift => shift.JobId == job.Id).Select(shift => shift.Id)
            .OrderBy(id => id).ToArrayAsync(cancellationToken);
        if (ids.Length > 0)
        {
            var slotStats = await _dbContext.Applications.AsNoTracking()
                .Where(item => item.JobId == job.Id && item.JobTimeSlotId != null)
                .GroupBy(item => item.JobTimeSlotId!.Value)
                .Select(g => new
                {
                    Id = g.Key,
                    Total = g.Count(),
                    Used = g.Count(item => item.Status == ApplicationStatus.Confirmed
                        || item.Status == ApplicationStatus.Completed
                        || (item.Status == ApplicationStatus.Offered && (!item.OfferExpiresAtUtc.HasValue || item.OfferExpiresAtUtc > nowUtc)))
                })
                .ToDictionaryAsync(x => x.Id, cancellationToken);

            foreach (var id in ids)
            {
                var current = (await _dbContext.JobTimeSlots.FromSqlInterpolated($"SELECT * FROM job_time_slots WHERE id = {id} FOR UPDATE")
                    .AsNoTracking().ToListAsync(cancellationToken)).Single();
                var requested = job.JobTimeSlots.SingleOrDefault(shift => shift.Id == id);
                slotStats.TryGetValue(id, out var stats);
                var any = (stats?.Total ?? 0) > 0;
                if (requested is null && any) throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.AppliedShiftCannotBeDeleted);
                if (requested is null) continue;
                if (any && (requested.WorkDate != current.WorkDate || requested.StartTime != current.StartTime || requested.EndTime != current.EndTime))
                    throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.AppliedShiftTimeCannotBeChanged);
                if (requested.Vacancies < (stats?.Used ?? 0)) throw new CampusJob.Application.Common.Exceptions.AppException(CampusJob.Application.Common.Exceptions.ErrorCode.ShiftVacanciesBelowReservedCount);
            }
        }
    }
    private readonly CampusJobDbContext _dbContext;
    private readonly IClock _clock;

    public JobRepository(CampusJobDbContext dbContext, IClock? clock = null)
    {
        _dbContext = dbContext;
        _clock = clock ?? new SystemClock();
    }

    public async Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Jobs
            .Include(j => j.Recruiter)
            .Include(j => j.JobTimeSlots)
            .Include(j => j.RecurringShifts)
            .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
    }

    public async Task<Job?> GetJobDetailAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Jobs
            .AsNoTracking()
            .Include(j => j.Category)
            .Include(j => j.Recruiter)
                .ThenInclude(r => r.User)
            .Include(j => j.RecurringShifts).ThenInclude(r => r.Applications)
            .Include(j => j.Applications)
            .Include(j => j.JobTimeSlots)
                .ThenInclude(s => s.Applications)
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
            .Include(j => j.RecurringShifts).ThenInclude(r => r.Applications)
            .Include(j => j.Applications)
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
            if (CampusJob.Application.Features.Jobs.JobAvailability.Count(job, now) <= 0) continue;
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
            .AsSplitQuery()
            .Include(c => c.Jobs)
                .ThenInclude(j => j.JobTimeSlots)
                    .ThenInclude(s => s.Applications)
            .Include(c => c.Jobs)
                .ThenInclude(j => j.RecurringShifts)
                    .ThenInclude(rs => rs.Applications)
            .Include(c => c.Jobs)
                .ThenInclude(j => j.Applications)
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
        var now = DateTime.UtcNow;
        var jobs = await _dbContext.Jobs.AsNoTracking().AsSplitQuery()
            .Include(j => j.Category)
            .Include(j => j.Recruiter).ThenInclude(r => r.User)
            .Include(j => j.JobTimeSlots).ThenInclude(s => s.Applications)
            .Include(j => j.RecurringShifts).ThenInclude(s => s.Applications)
            .Include(j => j.Applications)
            .Where(j => j.Status == JobStatus.Open && !j.IsHidden && (!j.ExpiredAtUtc.HasValue || j.ExpiredAtUtc > now))
            .Where(JobPublicationRules.ModerationApproved)
            .ToListAsync(cancellationToken);
        return jobs.Where(j => CampusJob.Application.Features.Jobs.JobAvailability.Count(j, now) > 0).ToArray();
    }

    public async Task<IReadOnlyList<Job>> GetCandidateJobsForMatchingAsync(
        double seekerLatitude,
        double seekerLongitude,
        double maxDistanceKm,
        int candidateLimit = 300,
        CancellationToken cancellationToken = default)
    {
        if (!_dbContext.Database.IsRelational())
            return await GetActiveJobsAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var effectiveLimit = candidateLimit > 0 ? candidateLimit : 300;
        var effectiveRadiusKm = maxDistanceKm > 0 ? maxDistanceKm : 10.0;
        var maxDistanceMeters = effectiveRadiusKm * 1000.0;
        var hasSeekerCoords = seekerLatitude != 0 || seekerLongitude != 0;

        var todayVn = DateOnly.FromDateTime(now.AddHours(7));
        var baseQuery = _dbContext.Jobs.AsNoTracking()
            .Where(j => j.Status == JobStatus.Open && !j.IsHidden && (!j.ExpiredAtUtc.HasValue || j.ExpiredAtUtc > now))
            .Where(JobPublicationRules.ModerationApproved)
            .Where(j =>
                (j.JobType == JobType.ProjectDeadline
                    && (!j.Deadline.HasValue || j.Deadline > now)
                    && (j.Vacancies <= 0 || j.Applications.Count(a => a.Status == ApplicationStatus.Confirmed || a.Status == ApplicationStatus.Completed) < j.Vacancies))
                || (j.JobType == JobType.SpecificShift
                    && j.JobTimeSlots.Any(s => s.WorkDate >= todayVn && s.Vacancies > 0
                        && s.Applications.Count(a => a.Status == ApplicationStatus.Confirmed || a.Status == ApplicationStatus.Completed) < s.Vacancies))
                || (j.JobType == JobType.RecurringParttime
                    && j.RecurringShifts.Any(r => r.EndDate >= todayVn && r.Vacancies > 0
                        && r.Applications.Count(a => a.Status == ApplicationStatus.Confirmed || a.Status == ApplicationStatus.Completed) < r.Vacancies)));

        long[] candidateIds;
        if (hasSeekerCoords)
        {
            var geometryFactory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
            var seekerPoint = geometryFactory.CreatePoint(new Coordinate(seekerLongitude, seekerLatitude));
            var boundingBox = CreateBoundingBox(geometryFactory, seekerLatitude, seekerLongitude, effectiveRadiusKm);

            // Pha 1a: Lọc ứng viên onsite qua Spatial Bounding Box (tận dụng SPATIAL INDEX) + ST_Distance chính xác
            var onsiteCandidateIds = await baseQuery
                .Where(j => !j.IsRemote && (
                    (j.Location.X == 0 && j.Location.Y == 0) ||
                    (boundingBox.Contains(j.Location) && j.Location.Distance(seekerPoint) <= maxDistanceMeters)))
                .OrderByDescending(j => j.Urgent)
                .ThenByDescending(j => j.FeaturedScore)
                .ThenBy(j => j.Location.Distance(seekerPoint))
                .Select(j => j.Id)
                .Take(effectiveLimit)
                .ToListAsync(cancellationToken);

            // Pha 1b: Lấy riêng tập ứng viên Remote để không bị các tin Remote chiếm hết hạn mức của tin gần nhà
            var remoteLimit = Math.Max(50, effectiveLimit / 3);
            var remoteCandidateIds = await baseQuery
                .Where(j => j.IsRemote)
                .OrderByDescending(j => j.Urgent)
                .ThenByDescending(j => j.FeaturedScore)
                .ThenByDescending(j => j.CreatedAtUtc)
                .Select(j => j.Id)
                .Take(remoteLimit)
                .ToListAsync(cancellationToken);

            candidateIds = onsiteCandidateIds.Concat(remoteCandidateIds).Distinct().ToArray();
        }
        else
        {
            candidateIds = await baseQuery
                .OrderByDescending(j => j.Urgent)
                .ThenByDescending(j => j.FeaturedScore)
                .ThenByDescending(j => j.CreatedAtUtc)
                .Select(j => j.Id)
                .Take(effectiveLimit)
                .ToArrayAsync(cancellationToken);
        }

        if (candidateIds.Length == 0)
            return Array.Empty<Job>();

        // Pha 2: Chỉ tải graph chi tiết cho tập ID ứng viên đã lọc ở SQL
        var jobs = await _dbContext.Jobs.AsNoTracking().AsSplitQuery()
            .Where(j => candidateIds.Contains(j.Id))
            .Include(j => j.Category)
            .Include(j => j.Recruiter).ThenInclude(r => r.User)
            .Include(j => j.JobTimeSlots).ThenInclude(s => s.Applications)
            .Include(j => j.RecurringShifts).ThenInclude(s => s.Applications)
            .Include(j => j.Applications)
            .ToListAsync(cancellationToken);

        return jobs.Where(j => CampusJob.Application.Features.Jobs.JobAvailability.Count(j, now) > 0).ToArray();
    }

    private static Geometry CreateBoundingBox(
        GeometryFactory geometryFactory,
        double latitude,
        double longitude,
        double radiusKm)
    {
        // Đệm 2% bán kính để không làm rơi các điểm sát biên do hình học elip WGS84
        var paddedKm = radiusKm * 1.02;
        var latDelta = Math.Min(80.0, paddedKm / 111.32);
        var cosLat = Math.Max(0.1, Math.Cos(latitude * Math.PI / 180.0));
        var lngDelta = Math.Min(170.0, paddedKm / (111.32 * cosLat));

        var minLat = Math.Max(-85.0, latitude - latDelta);
        var maxLat = Math.Min(85.0, latitude + latDelta);
        var minLng = Math.Max(-179.9, longitude - lngDelta);
        var maxLng = Math.Min(179.9, longitude + lngDelta);

        return geometryFactory.ToGeometry(new Envelope(minLng, maxLng, minLat, maxLat));
    }

    public async Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Jobs
            .Where(j => j.RecruiterId == recruiterId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Job>> GetPublicRecruiterJobsAsync(string recruiterId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Jobs.AsNoTracking()
            .Where(job => job.RecruiterId == recruiterId && !job.IsHidden && job.Status == JobStatus.Open)
            .Where(JobPublicationRules.ModerationApproved)
            .Include(job => job.JobTimeSlots)
            .Include(job => job.RecurringShifts)
            .Include(job => job.Applications)
            .AsSplitQuery()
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
            var nowUtc = DateTime.UtcNow;
            query = status.Value switch
            {
                JobStatus.Open => query.Where(j =>
                    j.Status == JobStatus.Open
                    && (!j.ExpiredAtUtc.HasValue || j.ExpiredAtUtc > nowUtc)
                    && (moderationFilter.HasValue
                        || (j.AiModerationStatus != JobAiModerationStatus.Rejected
                            && j.ManagerModerationStatus != JobManagerModerationStatus.Rejected))),
                JobStatus.Expired => query.Where(j =>
                    j.Status == JobStatus.Expired ||
                    (j.Status == JobStatus.Open && j.ExpiredAtUtc.HasValue && j.ExpiredAtUtc <= nowUtc)),
                _ => query.Where(j => j.Status == status.Value),
            };
        }

        if (isHidden.HasValue)
        {
            if (isHidden.Value && (!status.HasValue || status.Value == JobStatus.Open) && !moderationFilter.HasValue && !aiModerationStatus.HasValue)
            {
                var nowUtc = DateTime.UtcNow;
                query = query.Where(j =>
                    j.IsHidden
                    && j.Status == JobStatus.Open
                    && (!j.ExpiredAtUtc.HasValue || j.ExpiredAtUtc > nowUtc))
                    .Where(JobPublicationRules.ModerationApproved);
            }
            else
            {
                query = query.Where(j => j.IsHidden == isHidden.Value);
            }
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
            || CampusJob.Application.Features.Jobs.JobExpirationRules.IsExpired(job, nowUtc)).ToList();
    }

    public async Task<IReadOnlyList<Job>> SearchActiveJobsAsync(JobSearchCriteriaDto criteria, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        // Public jobs must be open, visible, unexpired, and approved by moderation.
        // A manager may approve a job flagged by AI.
        var jobsQuery = _dbContext.Jobs.AsNoTracking().Include(j => j.Category)
                                                      .Include(j => j.Recruiter)
                                                        .ThenInclude(r => r.User)
                                                      .Include(j => j.RecurringShifts).ThenInclude(r => r.Applications)
            .Include(j => j.Applications)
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

        if (CampusJob.Application.Features.Jobs.JobSearchSalary.HasSalaryFilter(criteria))
        {
            jobsQuery = jobsQuery.Where(j => j.Salary.HasValue && j.Salary.Value > 0);
        }

        if (criteria.Urgent.HasValue)
        {
            jobsQuery = jobsQuery.Where(j => j.Urgent == criteria.Urgent.Value);
        }

        if (criteria.JobType.HasValue) jobsQuery = jobsQuery.Where(j => j.JobType == criteria.JobType.Value);
        if (criteria.IsRemote.HasValue) jobsQuery = jobsQuery.Where(j => j.IsRemote == criteria.IsRemote.Value);
        var jobs = await jobsQuery.AsSplitQuery().ToListAsync(cancellationToken);
        return jobs.Where(job =>
            CampusJob.Application.Features.Jobs.JobSearchSalary.Matches(job, criteria) &&
            CampusJob.Application.Features.Jobs.JobSearchSchedule.Matches(job, criteria, now) &&
            CampusJob.Application.Features.Jobs.JobSearchLocation.Matches(job, criteria)).ToArray();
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
                RecruiterIsVerified = j.Recruiter.IsVerified
            })
            .ToListAsync(cancellationToken);

        if (jobRows.Count == 0)
        {
            return Array.Empty<FeaturedScoreInputDto>();
        }

        // Load only this keyset batch; all job types share the same seat/deadline policy.
        var jobIds = jobRows.Select(row => row.Id).ToArray();
        var capacityJobs = await _dbContext.Jobs.AsNoTracking().AsSplitQuery()
            .Where(job => jobIds.Contains(job.Id))
            .Include(job => job.JobTimeSlots).ThenInclude(slot => slot.Applications)
            .Include(job => job.RecurringShifts).ThenInclude(group => group.Applications)
            .Include(job => job.Applications)
            .ToArrayAsync(cancellationToken);
        var availabilityByJob = capacityJobs.ToDictionary(job => job.Id,
            job => CampusJob.Application.Features.Jobs.JobAvailability.Count(job, nowUtc) > 0);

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
                availabilityByJob[row.Id],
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

    public async Task<string?> GetLatestModerationReasonAsync(long jobId, CancellationToken cancellationToken = default)
    {
        var targetId = jobId.ToString(CultureInfo.InvariantCulture);
        return await _dbContext.ModerationActions
            .AsNoTracking()
            .Where(m => m.ContentType == ModerationActionContentType.Job
                && m.TargetId == targetId
                && !string.IsNullOrWhiteSpace(m.Reason))
            .OrderByDescending(m => m.CreatedAtUtc)
            .ThenByDescending(m => m.Id)
            .Select(m => m.Reason)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<LatestJobModerationActionInfo?> GetLatestModerationActionAsync(long jobId, CancellationToken cancellationToken = default)
    {
        var targetId = jobId.ToString(CultureInfo.InvariantCulture);
        return await _dbContext.ModerationActions
            .AsNoTracking()
            .Where(m => m.ContentType == ModerationActionContentType.Job
                && m.TargetId == targetId)
            .OrderByDescending(m => m.CreatedAtUtc)
            .ThenByDescending(m => m.Id)
            .Select(m => new LatestJobModerationActionInfo(m.Reason, m.NewStatus, m.CreatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<int> CountDraftJobsByRecruiterAsync(string recruiterId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Jobs
            .AsNoTracking()
            .CountAsync(j => j.RecruiterId == recruiterId && j.Status == JobStatus.Draft, cancellationToken);
    }

    public async Task DeleteAsync(Job job, CancellationToken cancellationToken = default)
    {
        _dbContext.Jobs.Remove(job);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
