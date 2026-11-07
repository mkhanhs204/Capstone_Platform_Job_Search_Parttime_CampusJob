using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using CampusJob.Domain.Rules;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class JobRepository : IJobRepository
{
    public async Task ValidateShiftChangesForUpdateAsync(Job job, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null) throw new InvalidOperationException("Shift changes require an active transaction.");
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
            .Include(j => j.JobTimeSlots)
                .ThenInclude(s => s.Applications)
            .Include(j => j.JobRequiredSkills)
                .ThenInclude(rs => rs.Skill)
            .Include(j => j.JobCandidateCriteria)
            .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Job>> GetFeaturedJobsAsync(int limit = 6, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        return await _dbContext.Jobs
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
            .OrderByDescending(j => j.Urgent)
            .ThenByDescending(j => j.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Categories
            .AsNoTracking()
            .Include(c => c.Jobs)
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
            .Include(j => j.Category)
            .Include(j => j.Recruiter)
                .ThenInclude(r => r.User)
            .Include(j => j.JobTimeSlots)
                .ThenInclude(ts => ts.Applications)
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
                // Tồn tại ít nhất 1 ca làm tương lai còn chỗ trống
                j.JobTimeSlots.Any(ts =>
                    ts.WorkDate >= today && // Ca làm từ hôm nay trở đi
                    ts.Vacancies > ts.Applications.Count(a =>
                        a.Status == ApplicationStatus.Confirmed || // Ứng viên đã được xác nhận đi làm
                        (a.Status == ApplicationStatus.Offered && a.OfferExpiresAtUtc > nowUtc) // Hoặc đang giữ chỗ offer chưa hết hạn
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

    public async Task<bool> AllSkillsExistAsync(IReadOnlyCollection<long> skillIds, CancellationToken cancellationToken = default)
    {
        if (skillIds.Count == 0)
        {
            return true;
        }
        var distinctIds = skillIds.Distinct().ToList();
        var existingCount = await _dbContext.Skills.CountAsync(s => distinctIds.Contains(s.Id), cancellationToken);

        return existingCount == distinctIds.Count;
    }

    public async Task<(IReadOnlyList<Job> Items, int TotalCount)> GetRecruiterJobsPagedAsync(string rectuiterId, string? keyword, JobStatus? status, bool? isHidden, JobAiModerationStatus? aiModerationStatus, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Jobs
            .AsNoTracking()
            .Include(j => j.Category)
            .Include(j => j.JobTimeSlots)
            .Include(j => j.Applications)
            .Where(j => j.RecruiterId == rectuiterId);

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
            .Include(j => j.JobRequiredSkills)
            .ThenInclude(rs => rs.Skill)
            .Include(j => j.JobCandidateCriteria)
            .Include(j => j.Applications)
            .ThenInclude(a => a.ApplicationCriteriaResults)
            .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var todayDate = DateOnly.FromDateTime(nowUtc);
        var currentTime = nowUtc.TimeOfDay;
        // Lay cac tin OPEN ma da qua han ExpiredAtUtc hoac co ca lam viec va tat ca cac ca lam viec deu ket thuc
        return await _dbContext.Jobs
            .Where(j => j.Status == JobStatus.Open &&
                ((j.ExpiredAtUtc.HasValue && j.ExpiredAtUtc.Value <= nowUtc) ||
                 (j.JobTimeSlots.Any() && j.JobTimeSlots.All(s =>
                     s.WorkDate < todayDate ||
                     (s.WorkDate == todayDate && s.EndTime <= currentTime)))))
            .ToListAsync(cancellationToken);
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
        if (criteria.CategoryId.HasValue && criteria.CategoryId.Value > 0)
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
}
