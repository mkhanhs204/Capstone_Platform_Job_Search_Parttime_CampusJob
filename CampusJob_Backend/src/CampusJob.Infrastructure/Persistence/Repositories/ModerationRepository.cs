using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Infrastructure.Persistence.Repositories
{
    public class ModerationRepository:IModerationRepository
    {
        private readonly CampusJobDbContext _context;
        public ModerationRepository(CampusJobDbContext context)
        {
            _context = context;
        }

        public async Task<IReadOnlyList<ModerationDto>> GetPendingJobsAsync(
            long? afterId, int take, ModerationJobFilters filters, CancellationToken cancellationToken = default)
        {
            var query = _context.Jobs.AsNoTracking()
                .Where(job => job.ManagerModerationStatus == JobManagerModerationStatus.Pending);

            if (afterId.HasValue)
                query = query.Where(job => job.Id < afterId.Value);
            if (filters.RecruiterId is not null)
            {
                var recruiterId = filters.RecruiterId.Trim();
                query = query.Where(job => job.RecruiterId == recruiterId);
            }
            if (filters.CategoryId.HasValue)
                query = query.Where(job => job.CategoryId == filters.CategoryId.Value);
            if (filters.Status.HasValue)
                query = query.Where(job => job.Status == filters.Status.Value);
            if (filters.AiModerationStatus.HasValue)
                query = query.Where(job => job.AiModerationStatus == filters.AiModerationStatus.Value);
            if (filters.IsHidden.HasValue)
                query = query.Where(job => job.IsHidden == filters.IsHidden.Value);
            if (filters.Urgent.HasValue)
                query = query.Where(job => job.Urgent == filters.Urgent.Value);
            if (!string.IsNullOrWhiteSpace(filters.Search))
            {
                var search = filters.Search.Trim();
                query = query.Where(job => job.Title.Contains(search) || job.Description.Contains(search) ||
                    job.Address.Contains(search));
            }
            if (filters.FromDateUtc.HasValue)
                query = query.Where(job => job.CreatedAtUtc >= filters.FromDateUtc.Value);
            if (filters.ToDateUtc.HasValue)
                query = query.Where(job => job.CreatedAtUtc <= filters.ToDateUtc.Value);

            return await query.OrderByDescending(job => job.Id)
                .Take(take)
                .Select(job => new ModerationDto
                {
                    JobType = job.JobType, IsRemote = job.IsRemote, Deadline = job.Deadline.HasValue ? DateTime.SpecifyKind(job.Deadline.Value, DateTimeKind.Utc) : (DateTime?)null,
                    Vacancies = job.JobType == JobType.RecurringParttime ? job.RecurringShifts.Sum(r => r.Vacancies) : job.Vacancies,
                    SalaryType = job.SalaryType, CoverImageUrl = job.CoverImageUrl,
                    RecurringShifts = job.RecurringShifts.Select(r => new ModerationRecurringShiftDto(r.Id,r.ShiftName,r.DaysOfWeek,r.StartDate,r.EndDate,r.StartTime,r.EndTime,r.Vacancies)).ToArray(),
                    Id = job.Id,
                    RecruiterId = job.RecruiterId,
                    Title = job.Title,
                    Description = job.Description,
                    Requirements = job.Requirements,
                    Address = job.Address,
                    Salary = job.Salary,
                    Status = job.Status,
                    IsHidden = job.IsHidden,
                    AiModerationStatus = job.AiModerationStatus,
                    AiModerationResultJson = job.AiModerationResultJson,
                    ManagerModerationStatus = job.ManagerModerationStatus,
                    Version = job.Version,
                    CreatedAtUtc = job.CreatedAtUtc,
                    ExpiredAtUtc = job.ExpiredAtUtc
                })
                .ToListAsync(cancellationToken);
        }
        public async Task<IReadOnlyList<ModerationDto>> GetHistoryJobsAsync(
           long? afterId, int take, ModerationJobFilters filters, CancellationToken cancellationToken = default)
        {
            var query = _context.Jobs.AsNoTracking()
               .Where(job =>job.ManagerModerationStatus == JobManagerModerationStatus.Approved ||
                            job.ManagerModerationStatus == JobManagerModerationStatus.Rejected ||
                            job.ManagerModerationStatus == JobManagerModerationStatus.ChangesRequested);

            if (afterId.HasValue)
                query = query.Where(job => job.Id < afterId.Value);
            if (filters.RecruiterId is not null)
            {
                var recruiterId = filters.RecruiterId.Trim();
                query = query.Where(job => job.RecruiterId == recruiterId);
            }
            if (filters.CategoryId.HasValue)
                query = query.Where(job => job.CategoryId == filters.CategoryId.Value);
            if (filters.Status.HasValue)
                query = query.Where(job => job.Status == filters.Status.Value);
            if (filters.AiModerationStatus.HasValue)
                query = query.Where(job => job.AiModerationStatus == filters.AiModerationStatus.Value);
            if (filters.IsHidden.HasValue)
                query = query.Where(job => job.IsHidden == filters.IsHidden.Value);
            if (filters.Urgent.HasValue)
                query = query.Where(job => job.Urgent == filters.Urgent.Value);
            if (!string.IsNullOrWhiteSpace(filters.Search))
            {
                var search = filters.Search.Trim();
                query = query.Where(job => job.Title.Contains(search) || job.Description.Contains(search) ||
                    job.Address.Contains(search));
            }
            if (filters.FromDateUtc.HasValue)
                query = query.Where(job => job.CreatedAtUtc >= filters.FromDateUtc.Value);
            if (filters.ToDateUtc.HasValue)
                query = query.Where(job => job.CreatedAtUtc <= filters.ToDateUtc.Value);

            return await query.OrderByDescending(job => job.Id)
                .Take(take)
                .Select(job => new ModerationDto
                {
                    JobType = job.JobType, IsRemote = job.IsRemote, Deadline = job.Deadline.HasValue ? DateTime.SpecifyKind(job.Deadline.Value, DateTimeKind.Utc) : (DateTime?)null,
                    Vacancies = job.JobType == JobType.RecurringParttime ? job.RecurringShifts.Sum(r => r.Vacancies) : job.Vacancies,
                    SalaryType = job.SalaryType, CoverImageUrl = job.CoverImageUrl,
                    RecurringShifts = job.RecurringShifts.Select(r => new ModerationRecurringShiftDto(r.Id,r.ShiftName,r.DaysOfWeek,r.StartDate,r.EndDate,r.StartTime,r.EndTime,r.Vacancies)).ToArray(),
                    Id = job.Id,
                    RecruiterId = job.RecruiterId,
                    Title = job.Title,
                    Description = job.Description,
                    Requirements = job.Requirements,
                    Address = job.Address,
                    Salary = job.Salary,
                    Status = job.Status,
                    IsHidden = job.IsHidden,
                    AiModerationStatus = job.AiModerationStatus,
                    AiModerationResultJson = job.AiModerationResultJson,
                    ManagerModerationStatus = job.ManagerModerationStatus,
                    Version = job.Version,
                    CreatedAtUtc = job.CreatedAtUtc,
                    ExpiredAtUtc = job.ExpiredAtUtc
                })
                .ToListAsync(cancellationToken);
        }

        public async Task CreateModerationActionAsync(ModerationAction moderation, CancellationToken cancellationToken = default)
        {
            await _context.ModerationActions.AddAsync(moderation, cancellationToken);
        }

        public Task<Job?> GetJobForModerationAsync(long id, CancellationToken cancellationToken = default) =>
            _context.Jobs.AsTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        public Task<Post?> GetPostForModerationAsync(long id, CancellationToken cancellationToken = default) =>
            _context.Posts.AsTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        public Task<PostComment?> GetCommentForModerationAsync(long id, CancellationToken cancellationToken = default) =>
            _context.PostComments.AsTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        public Task<Review?> GetReviewForModerationAsync(long id, CancellationToken cancellationToken = default) =>
            _context.Reviews.AsTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        public Task<User?> GetUserForModerationAsync(string id, CancellationToken cancellationToken = default) =>
            _context.Users.AsTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        public Task<Domain.Entities.Application?> GetApplicationForModerationAsync(long id, CancellationToken cancellationToken = default) =>
            _context.Applications.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    }
}
