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

    public Task<IReadOnlyList<CandidateHistoricalReviewDto>> GetCandidateHistoricalReviewsAsync(
        string jobSeekerId,
        string currentRecruiterId,
        int? take = null,
        CancellationToken cancellationToken = default)
        => QueryCandidateHistoricalReviewsAsync(jobSeekerId, currentRecruiterId, skip: null, take: take, cancellationToken: cancellationToken);

    public Task<IReadOnlyList<CandidateHistoricalReviewDto>> GetCandidateHistoricalReviewsAsync(
        string jobSeekerId,
        string currentRecruiterId,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
        => QueryCandidateHistoricalReviewsAsync(jobSeekerId, currentRecruiterId, skip: skip, take: take, cancellationToken: cancellationToken);

    private async Task<IReadOnlyList<CandidateHistoricalReviewDto>> QueryCandidateHistoricalReviewsAsync(
        string jobSeekerId,
        string currentRecruiterId,
        int? skip,
        int? take,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Domain.Entities.Review> query = context.Reviews
            .AsNoTracking()
            .Where(r => r.JobSeekerId == jobSeekerId && !r.IsHidden)
            .OrderByDescending(r => r.Id);

        if (skip.HasValue && skip.Value > 0)
            query = query.Skip(skip.Value);

        var page = take.HasValue && take.Value > 0 ? query.Take(take.Value) : query;

        var items = await (
            from review in page
            join recruiter in context.Recruiters on review.RecruiterId equals recruiter.Id into recruiters
            from recruiter in recruiters.DefaultIfEmpty()
            join author in context.Users on review.RecruiterId equals author.Id into authors
            from author in authors.DefaultIfEmpty()
            orderby review.Id descending
            select new
            {
                review.Id,
                review.Rating,
                review.Comment,
                review.CreatedAtUtc,
                JobId = review.Application.JobId,
                JobTitle = review.Application.Job.Title,
                review.RecruiterId,
                CompanyName = recruiter == null ? null : recruiter.CompanyName,
                CompanyLogo = recruiter == null ? null : recruiter.LogoUrl,
                IsVerified = recruiter != null && recruiter.IsVerified,
                AuthorName = author == null ? null : author.FullName ?? author.Username,
                AuthorAvatar = author == null ? null : author.AvatarUrl
            }).ToListAsync(cancellationToken);

        return items.Select(x => new CandidateHistoricalReviewDto
        {
            ReviewId = x.Id,
            Rating = (int)x.Rating,
            Comment = x.Comment,
            CreatedAtUtc = x.CreatedAtUtc,
            JobId = x.JobId,
            JobTitle = x.JobTitle,
            CompanyName = !string.IsNullOrWhiteSpace(x.CompanyName) ? x.CompanyName : (!string.IsNullOrWhiteSpace(x.AuthorName) ? x.AuthorName : "Nhà tuyển dụng"),
            CompanyLogoUrl = !string.IsNullOrWhiteSpace(x.CompanyLogo) ? x.CompanyLogo : x.AuthorAvatar,
            IsCompanyVerified = x.IsVerified,
            IsCurrentRecruiter = string.Equals(x.RecruiterId, currentRecruiterId, StringComparison.OrdinalIgnoreCase)
        }).ToList();
    }

    public async Task<bool> ExistsByApplicationIdAsync(long applicationId, CancellationToken cancellationToken = default)
    {
        return await context.Reviews.AnyAsync(r => r.ApplicationId == applicationId, cancellationToken);
    }

    public async Task AddAsync(Domain.Entities.Review review, CancellationToken cancellationToken = default)
    {
        await context.Reviews.AddAsync(review, cancellationToken);
    }

    public async Task<Domain.Entities.Review?> GetByIdAsync(long reviewId, CancellationToken cancellationToken = default)
    {
        return await context.Reviews
            .Include(r => r.Application)
                .ThenInclude(a => a.Job)
            .FirstOrDefaultAsync(r => r.Id == reviewId, cancellationToken);
    }

    public async Task<ReviewDto?> GetReviewDtoByIdAsync(long reviewId, CancellationToken cancellationToken = default)
    {
        return await (
            from review in context.Reviews.AsNoTracking().Where(r => r.Id == reviewId)
            join recruiter in context.Recruiters on review.RecruiterId equals recruiter.Id into recruiters
            from recruiter in recruiters.DefaultIfEmpty()
            join author in context.Users on review.RecruiterId equals author.Id into authors
            from author in authors.DefaultIfEmpty()
            join candidate in context.Users on review.JobSeekerId equals candidate.Id into candidates
            from candidate in candidates.DefaultIfEmpty()
            select new ReviewDto
            {
                Id = review.Id,
                ApplicationId = review.ApplicationId,
                JobId = review.Application != null ? review.Application.JobId : 0,
                JobTitle = review.Application != null && review.Application.Job != null ? review.Application.Job.Title : string.Empty,
                RecruiterId = review.RecruiterId,
                RecruiterName = author == null ? null : author.FullName ?? author.Username,
                CompanyName = recruiter == null ? null : recruiter.CompanyName,
                JobSeekerId = review.JobSeekerId,
                JobSeekerName = candidate == null ? null : candidate.FullName ?? candidate.Username,
                Rating = review.Rating,
                Comment = review.Comment,
                IsHidden = review.IsHidden,
                CreatedAtUtc = review.CreatedAtUtc
            }).FirstOrDefaultAsync(cancellationToken);
    }
}
