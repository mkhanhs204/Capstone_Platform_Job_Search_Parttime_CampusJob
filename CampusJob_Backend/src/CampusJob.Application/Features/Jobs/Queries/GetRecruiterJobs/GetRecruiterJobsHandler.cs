using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobs
{
    public class GetRecruiterJobsHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IJobRepository _jobRepository;

        public GetRecruiterJobsHandler(ICurrentUser currentUser, IJobRepository jobRepository)
        {
            _currentUser = currentUser;
            _jobRepository = jobRepository;
        }

        public async Task<Result<PaginatedResult<RecruiterJobSummaryDto>>> HandleAsync (GetRecruiterJobsQuery query, CancellationToken cancellationToken = default)
        {
            var recruiterId = _currentUser.UserId;
            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
                throw new AppException(ErrorCode.AuthenticationRequired);

            if (query.Keyword?.Trim().Length > 200)
                throw new ValidationException(nameof(query.Keyword), "Search keyword cannot exceed 200 characters.");

            var pageNumber = query.PageNumber <1 ? 1: query.PageNumber;
            var pageSize = query.PageSize switch
            {
                < 1 => 10,
                > 50 => 50,
                _ => query.PageSize,
            };

            var (jobs, totalCount) = await _jobRepository.GetRecruiterJobsPagedAsync(
                recruiterId, query.Keyword, query.Status, query.IsHidden, query.AiModerationStatus,
                query.ModerationFilter, query.PublicOnly, pageNumber, pageSize, cancellationToken);

            var dtos = jobs.Select(j=> new RecruiterJobSummaryDto {
                Id = j.Id, CategoryId = j.CategoryId,
                CategoryName = j.Category?.Name ?? string.Empty,
                Title = j.Title,
                Urgent = j.Urgent,
                Address = j.Address,
                CoverImageUrl = j.CoverImageUrl,
                Salary = j.Salary,
                SalaryType = j.SalaryType,
                Status = j.Status,
                IsHidden = j.IsHidden,
                AiModerationStatus = j.AiModerationStatus,
                ManagerModerationStatus = j.ManagerModerationStatus,
                CreatedAtUtc = DateTime.SpecifyKind(j.CreatedAtUtc, DateTimeKind.Utc),
                ExpiredAtUtc = j.ExpiredAtUtc.HasValue ? DateTime.SpecifyKind(j.ExpiredAtUtc.Value, DateTimeKind.Utc) : null,
                JobType = j.JobType,
                Deadline = j.Deadline.HasValue ? DateTime.SpecifyKind(j.Deadline.Value, DateTimeKind.Utc) : null,
                IsRemote = j.IsRemote,
                TotalShifts = j.JobTimeSlots.Count,
                TotalRecurringShifts = j.RecurringShifts.Count,
                TotalVacancies = j.JobType switch
                {
                    JobType.RecurringParttime => j.RecurringShifts.Sum(rs => rs.Vacancies),
                    JobType.ProjectDeadline => j.Vacancies,
                    _ => j.JobTimeSlots.Sum(s => s.Vacancies)
                },
                TotalConfirmed = j.Applications.Count(a => a.Status == ApplicationStatus.Confirmed || a.Status == ApplicationStatus.Completed),
                TotalApplications = j.Applications.Count
            }).ToList();

            var paginated = new PaginatedResult<RecruiterJobSummaryDto>(dtos, totalCount, pageNumber, pageSize);
            return Result<PaginatedResult<RecruiterJobSummaryDto>>.Success(paginated);
        }
    }
}
