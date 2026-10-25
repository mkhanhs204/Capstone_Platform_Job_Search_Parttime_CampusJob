using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Threading;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class JobRepository : IJobRepository
{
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
                     && j.AiModerationStatus == JobAiModerationStatus.Approved
                     && (j.ManagerModerationStatus == JobManagerModerationStatus.NotRequired || j.ManagerModerationStatus == JobManagerModerationStatus.Approved)
                     && (j.ExpiredAtUtc == null || j.ExpiredAtUtc > now))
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
        return await _dbContext.Jobs
            .Include(j => j.JobTimeSlots)
            .Where(j => j.Status == JobStatus.Open)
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
        if(skillIds.Count == 0)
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
            query = query.Where(j=>j.Title.Contains(normalizedKeyword));
        }

        if (status.HasValue)
        {
            query = query.Where(j=>j.Status == status.Value);
        }

        if (isHidden.HasValue)
        {
            query = query.Where(j => j.IsHidden == isHidden.Value);
        }

        if (aiModerationStatus.HasValue)
        {
            query = query.Where(j=>j.AiModerationStatus == aiModerationStatus.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query.OrderByDescending(j=>j.CreatedAtUtc)
            .ThenByDescending(j=>j.Id)
            .Skip((pageNumber -1) * pageSize)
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
            .Include(j=>j.JobRequiredSkills)
            .ThenInclude(rs => rs.Skill)
            .Include(j=> j.JobCandidateCriteria)
            .Include(j=> j.Applications)
            .FirstOrDefaultAsync(j=>j.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync (DateTime nowUtc, CancellationToken cancellationToken = default)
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
}
