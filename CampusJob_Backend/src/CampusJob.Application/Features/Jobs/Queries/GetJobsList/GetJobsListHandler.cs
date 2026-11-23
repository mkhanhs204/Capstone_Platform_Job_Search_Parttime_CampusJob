using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using CampusJob.Domain.Services;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Application.Features.Jobs.Queries.GetJobsList;

public class GetJobsListHandler
{
    private readonly IJobRepository _jobRepository;
    private readonly ICurrentUser _currentUser;

    public GetJobsListHandler(IJobRepository jobRepository, ICurrentUser currentUser)
    {
        _jobRepository = jobRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<PaginatedResult<JobSummaryDto>>> HandleAsync(
        GetJobsListQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.JobType.HasValue && !Enum.IsDefined(query.JobType.Value)) throw new CampusJob.Application.Common.Exceptions.ValidationException("JobType", "Invalid job type.");
        var page = query.Page <= 0 ? 1 : query.Page;
        var pageSize = query.PageSize <= 0 ? 10 : Math.Min(query.PageSize, 50);

        var categoryIdSet = new HashSet<int>();
        if (query.CategoryIds != null && query.CategoryIds.Count > 0)
        {
            foreach (var cid in query.CategoryIds)
            {
                if (cid > 0) categoryIdSet.Add(cid);
            }
        }
        if (!string.IsNullOrWhiteSpace(query.Categories))
        {
            foreach (var part in query.Categories.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (int.TryParse(part, out var cid) && cid > 0)
                {
                    categoryIdSet.Add(cid);
                }
            }
        }
        if (query.CategoryId.HasValue && query.CategoryId.Value > 0)
        {
            categoryIdSet.Add(query.CategoryId.Value);
        }

        var resolvedProvinceName = JobSearchLocation.ResolveProvinceName(query.ProvinceCode, query.ProvinceName);
        var resolvedDistrictName = string.IsNullOrWhiteSpace(query.DistrictName) ? null : query.DistrictName.Trim();

        var criteria = new JobSearchCriteriaDto(
            Keyword: query.Keyword,
            CategoryId: query.CategoryId,
            CategoryIds: categoryIdSet.Count > 0 ? categoryIdSet : null,
            MinSalary: query.MinSalary,
            MaxSalary: query.MaxSalary,
            Urgent: query.Urgent,
            WorkDate: query.WorkDate,
            StartTime: query.StartTime,
            EndTime: query.EndTime,
            ProvinceName: resolvedProvinceName,
            DistrictName: resolvedDistrictName
        );

        var jobList = await _jobRepository.SearchActiveJobsAsync(criteria with { JobType=query.JobType, IsRemote=query.IsRemote }, cancellationToken);

        var savedJobIds = new HashSet<long>();
        if (_currentUser.IsAuthenticated && !string.IsNullOrWhiteSpace(_currentUser.UserId))
        {
            savedJobIds = await _jobRepository.GetSavedJobIdsBySeekerAsync(_currentUser.UserId, cancellationToken);
        }

        GeoLocation? userLoc = null;
        if (query.Latitude.HasValue && query.Longitude.HasValue)
        {
            userLoc = new GeoLocation(query.Latitude.Value, query.Longitude.Value);
        }

        var now = DateTime.UtcNow;
        var scoredItems = new List<(JobSummaryDto Summary, decimal EquivalentHourlyRate)>(jobList.Count);

        foreach (var job in jobList)
        {
            if (!JobSearchSalary.Matches(job, criteria))
            {
                continue;
            }

            if (!JobSearchLocation.Matches(job, criteria))
            {
                continue;
            }

            double? distanceKm = null;
            if (userLoc is not null && job.Location is not null)
            {
                var jobLoc = new GeoLocation(job.Location.Y, job.Location.X);
                distanceKm = Math.Round(userLoc.CalculateDistanceKm(jobLoc), 2);

                if (!job.IsRemote && query.RadiusKm.HasValue && query.RadiusKm.Value > 0 && distanceKm > query.RadiusKm.Value)
                {
                    continue;
                }
            }

            var nextShift = JobSearchSchedule.NextAvailableOccurrence(job, criteria, now);
            if (JobSearchSchedule.HasScheduleFilter(criteria) && !nextShift.HasValue) continue;

            var availableShiftsCount = JobAvailability.Count(job, now);

            // Phương án 1: Tự động ẩn các tin tuyển dụng đã hết ca (không còn ca nào có chỗ trống)
            if (availableShiftsCount <= 0)
            {
                continue;
            }

            var equivalentHourlyRate = SalaryNormalizer.CalculateEquivalentHourlyRate(job);

            scoredItems.Add((new JobSummaryDto(
                Id: job.Id,
                Title: job.Title,
                CompanyName: job.Recruiter?.CompanyName ?? string.Empty,
                CompanyAvatarUrl: job.Recruiter?.LogoUrl ?? job.Recruiter?.User?.AvatarUrl,
                CategoryId: job.CategoryId,
                CategoryName: job.Category?.Name ?? string.Empty,
                Address: job.Address,
                Latitude: job.Location?.Y ?? 0,
                Longitude: job.Location?.X ?? 0,
                SalaryPerHour: job.Salary,
                Urgent: job.Urgent,
                DistanceKm: distanceKm,
                NextWorkDate: nextShift?.WorkDate,
                NextStartTime: nextShift?.StartTime,
                NextEndTime: nextShift?.EndTime,
                AvailableShiftsCount: availableShiftsCount,
                MatchScore: null,
                IsSaved: savedJobIds.Contains(job.Id),
                CreatedAtUtc: job.CreatedAtUtc) {
                JobType=job.JobType,
                IsRemote=job.IsRemote,
                CoverImageUrl=job.CoverImageUrl,
                Deadline=CampusJob.Application.Features.Applications.ApplicationWorkMapping.AsUtc(job.Deadline),
                SalaryType=job.SalaryType,
                IsCompanyVerified=job.Recruiter?.IsVerified ?? false,
                VerifiedEmployerType=RecruiterVerificationRules.ToEmployerTypeCode(job.Recruiter?.VerifiedEmployerType),
                VerificationBadgeLabel=RecruiterVerificationRules.GetBadgeLabel(job.Recruiter?.IsVerified ?? false, job.Recruiter?.VerifiedEmployerType)
            }, equivalentHourlyRate));
        }

        var isAsc = string.Equals(query.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        var items = (query.SortBy?.Trim().ToLowerInvariant()) switch
        {
            "salary" => isAsc
                ? scoredItems.OrderByDescending(x => x.Summary.Urgent).ThenBy(x => x.EquivalentHourlyRate).Select(x => x.Summary).ToList()
                : scoredItems.OrderByDescending(x => x.Summary.Urgent).ThenByDescending(x => x.EquivalentHourlyRate).Select(x => x.Summary).ToList(),

            "distance" when userLoc is not null => isAsc
                ? scoredItems.OrderByDescending(x => x.Summary.Urgent).ThenBy(x => x.Summary.DistanceKm ?? double.MaxValue).Select(x => x.Summary).ToList()
                : scoredItems.OrderByDescending(x => x.Summary.Urgent).ThenByDescending(x => x.Summary.DistanceKm ?? 0d).Select(x => x.Summary).ToList(),

            _ => isAsc
                ? scoredItems.OrderByDescending(x => x.Summary.Urgent).ThenBy(x => x.Summary.CreatedAtUtc).Select(x => x.Summary).ToList()
                : scoredItems.OrderByDescending(x => x.Summary.Urgent).ThenByDescending(x => x.Summary.CreatedAtUtc).Select(x => x.Summary).ToList()
        };

        var totalCount = items.Count;
        var pagedItems = items
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        var paginatedResult = new PaginatedResult<JobSummaryDto>(pagedItems, totalCount, page, pageSize);
        return Result<PaginatedResult<JobSummaryDto>>.Success(paginatedResult);
    }
}
