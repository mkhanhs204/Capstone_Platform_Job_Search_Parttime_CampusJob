using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Reviews.DTOs;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class ReviewRepository(CampusJobDbContext context) : IReviewRepository
{
    public async Task<IReadOnlyList<ReviewDto>> GetReviewsAsync(
        long? afterId,
        int take,
        int? rating,
        bool? isHidden,
        string? recruiterId,
        string? jobSeekerId,
        long? jobId,
        CancellationToken cancellationToken = default)
    {
        var query = context.Reviews.AsNoTracking();

        if (afterId.HasValue)
            query = query.Where(review => review.Id < afterId.Value);
        if (rating.HasValue)
            query = query.Where(review => review.Rating == rating.Value);
        if (isHidden.HasValue)
            query = query.Where(review => review.IsHidden == isHidden.Value);
        if (recruiterId is not null)
            query = query.Where(review => review.RecruiterId == recruiterId);
        if (jobSeekerId is not null)
            query = query.Where(review => review.JobSeekerId == jobSeekerId);
        if (jobId.HasValue)
            query = query.Where(review => review.Application.JobId == jobId.Value);

        var page = query.OrderByDescending(review => review.Id).Take(take);

        // Left joins preserve reviews even when an associated user profile is unavailable.
        return await (
            from review in page
            join recruiter in context.Recruiters on review.RecruiterId equals recruiter.Id into recruiters
            from recruiter in recruiters.DefaultIfEmpty()
            join author in context.Users on review.RecruiterId equals author.Id into authors
            from author in authors.DefaultIfEmpty()
            join candidate in context.Users on review.JobSeekerId equals candidate.Id into candidates
            from candidate in candidates.DefaultIfEmpty()
            orderby review.Id descending
            select new ReviewDto
            {
                Id = review.Id,
                ApplicationId = review.ApplicationId,
                JobId = review.Application.JobId,
                JobTitle = review.Application.Job.Title,
                RecruiterId = review.RecruiterId,
                RecruiterName = author == null ? null : author.FullName ?? author.Username,
                CompanyName = recruiter == null ? null : recruiter.CompanyName,
                JobSeekerId = review.JobSeekerId,
                JobSeekerName = candidate == null ? null : candidate.FullName ?? candidate.Username,
                Rating = review.Rating,
                Comment = review.Comment,
                IsHidden = review.IsHidden,
                CreatedAtUtc = review.CreatedAtUtc
            }).ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsByApplicationIdAsync(long applicationId, CancellationToken cancellationToken = default)
    {
        return await context.Reviews.AnyAsync(r => r.ApplicationId == applicationId, cancellationToken);
    }

    public async Task AddAsync (Domain.Entities.Review review,  CancellationToken cancellationToken = default)
    {
        await context.Reviews.AddAsync(review, cancellationToken);
    }
}
