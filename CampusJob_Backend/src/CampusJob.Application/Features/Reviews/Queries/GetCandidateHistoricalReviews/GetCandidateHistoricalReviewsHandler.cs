// File: src/CampusJob.Application/Features/Reviews/Queries/GetCandidateHistoricalReviews/GetCandidateHistoricalReviewsHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Reviews.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Reviews.Queries.GetCandidateHistoricalReviews;

public class GetCandidateHistoricalReviewsHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IApplicationRepository _applicationRepository;
    private readonly IReviewRepository _reviewRepository;

    public GetCandidateHistoricalReviewsHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IApplicationRepository applicationRepository,
        IReviewRepository reviewRepository)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _applicationRepository = applicationRepository;
        _reviewRepository = reviewRepository;
    }

    public async Task<Result<CandidateHistoricalReviewsResponseDto>> HandleAsync(
        GetCandidateHistoricalReviewsQuery query,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var job = await _jobRepository.GetByIdAsync(query.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.JobForbidden);

        var app = await _applicationRepository.GetCandidateApplicationDetailAsync(query.JobId, query.ApplicationId, cancellationToken);
        if (app is null)
            throw new AppException(ErrorCode.ApplicationNotFound);

        var pageNumber = query.PageNumber < 1 ? 1 : query.PageNumber;
        var pageSize = query.PageSize <= 0 ? 20 : Math.Min(query.PageSize, 50);
        var skip = (pageNumber - 1) * pageSize;

        var fetched = await _reviewRepository.GetCandidateHistoricalReviewsAsync(
            jobSeekerId: app.JobSeekerId,
            currentRecruiterId: recruiterId,
            skip: skip,
            take: pageSize + 1,
            cancellationToken: cancellationToken);

        var hasMore = fetched.Count > pageSize;
        var reviews = hasMore ? fetched.Take(pageSize).ToList() : fetched;

        var reputationMap = await _applicationRepository.GetCandidatesReputationStatsAsync(new[] { app.JobSeekerId }, cancellationToken);
        reputationMap.TryGetValue(app.JobSeekerId, out var rep);

        var response = new CandidateHistoricalReviewsResponseDto
        {
            AverageRating = rep.AverageRating,
            TotalReviewsCount = rep.TotalReviews,
            PageNumber = pageNumber,
            PageSize = pageSize,
            HasMore = hasMore,
            Reviews = reviews
        };

        return Result<CandidateHistoricalReviewsResponseDto>.Success(response);
    }
}
