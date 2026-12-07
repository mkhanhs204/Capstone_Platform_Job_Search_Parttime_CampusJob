using System.Globalization;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Reviews.DTOs;
using CampusJob.Domain.Enums;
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
        var eligibleReviewIds = await context.Reviews
            .AsNoTracking()
            .Where(r => r.JobSeekerId == jobSeekerId
                        && !r.IsHidden
                        && (r.Application.Job.IsRemote || r.Application.Job.JobType == JobType.ProjectDeadline))
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);

        if (eligibleReviewIds.Count == 0)
            return Array.Empty<CandidateHistoricalReviewDto>();

        var targetIdStrings = eligibleReviewIds
            .Select(id => id.ToString(CultureInfo.InvariantCulture))
            .ToList();

        var activeDisputedTargetIds = await context.Reports
            .AsNoTracking()
            .Where(rep => rep.TargetType == ReportTargetType.Review
                          && (rep.Status == ReportStatus.Pending || rep.Status == ReportStatus.InReview)
                          && targetIdStrings.Contains(rep.TargetId))
            .Select(rep => rep.TargetId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var disputedReviewIds = new HashSet<long>();
        foreach (var rawId in activeDisputedTargetIds)
        {
            if (long.TryParse(rawId, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedId) && parsedId > 0)
            {
                disputedReviewIds.Add(parsedId);
            }
        }

        IQueryable<Domain.Entities.Review> query = context.Reviews
            .AsNoTracking()
            .Where(r => r.JobSeekerId == jobSeekerId
                        && !r.IsHidden
                        && (r.Application.Job.IsRemote || r.Application.Job.JobType == JobType.ProjectDeadline));

        if (disputedReviewIds.Count > 0)
        {
            query = query.Where(r => !disputedReviewIds.Contains(r.Id));
        }

        query = query.OrderByDescending(r => r.Id);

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

        return items.Select(x =>
        {
            var isCurrent = string.Equals(x.RecruiterId, currentRecruiterId, StringComparison.OrdinalIgnoreCase);
            return new CandidateHistoricalReviewDto
            {
                ReviewId = x.Id,
                Rating = (int)x.Rating,
                Comment = x.Comment,
                CreatedAtUtc = x.CreatedAtUtc,
                // Bảo vệ thông tin nội bộ của NTD khác: chỉ hiển thị tên tin tuyển dụng với đánh giá của chính NTD đang xem
                JobId = isCurrent ? x.JobId : 0,
                JobTitle = isCurrent ? x.JobTitle : string.Empty,
                CompanyName = !string.IsNullOrWhiteSpace(x.CompanyName) ? x.CompanyName : (!string.IsNullOrWhiteSpace(x.AuthorName) ? x.AuthorName : "Nhà tuyển dụng"),
                CompanyLogoUrl = !string.IsNullOrWhiteSpace(x.CompanyLogo) ? x.CompanyLogo : x.AuthorAvatar,
                IsCompanyVerified = x.IsVerified,
                IsCurrentRecruiter = isCurrent
            };
        }).ToList();
    }

    public async Task<IReadOnlyList<MyReviewItemDto>> GetMyReviewsAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        var items = await (
            from review in context.Reviews.AsNoTracking()
                .Where(r => r.JobSeekerId == jobSeekerId &&
                            (r.Application.Job.IsRemote || r.Application.Job.JobType == JobType.ProjectDeadline))
            join recruiter in context.Recruiters on review.RecruiterId equals recruiter.Id into recruiters
            from recruiter in recruiters.DefaultIfEmpty()
            join author in context.Users on review.RecruiterId equals author.Id into authors
            from author in authors.DefaultIfEmpty()
            orderby review.Id descending
            select new
            {
                review.Id,
                review.ApplicationId,
                JobId = review.Application.JobId,
                JobTitle = review.Application.Job.Title,
                JobType = review.Application.Job.JobType,
                IsRemote = review.Application.Job.IsRemote,
                review.Rating,
                review.Comment,
                review.CreatedAtUtc,
                review.IsHidden,
                CompanyName = recruiter == null ? null : recruiter.CompanyName,
                CompanyLogo = recruiter == null ? null : recruiter.LogoUrl,
                IsVerified = recruiter != null && recruiter.IsVerified,
                AuthorName = author == null ? null : author.FullName ?? author.Username,
                AuthorAvatar = author == null ? null : author.AvatarUrl
            }).ToListAsync(cancellationToken);

        if (items.Count == 0)
            return Array.Empty<MyReviewItemDto>();

        var targetIds = items
            .Select(x => x.Id.ToString(CultureInfo.InvariantCulture))
            .Distinct()
            .ToList();

        var myReports = await context.Reports
            .AsNoTracking()
            .Where(r => r.TargetType == ReportTargetType.Review &&
                        r.ReporterId == jobSeekerId &&
                        targetIds.Contains(r.TargetId))
            .OrderByDescending(r => r.Id)
            .Select(r => new { r.Id, r.TargetId, r.Status })
            .ToListAsync(cancellationToken);

        var latestReportByTargetId = myReports
            .GroupBy(r => r.TargetId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var reportIds = latestReportByTargetId.Values.Select(r => r.Id).ToList();
        var moderationNotesByReportId = reportIds.Count > 0
            ? (await context.ModerationActions
                .AsNoTracking()
                .Where(m => m.ReportId.HasValue && reportIds.Contains(m.ReportId.Value))
                .OrderByDescending(m => m.Id)
                .Select(m => new { ReportId = m.ReportId!.Value, m.Reason })
                .ToListAsync(cancellationToken))
                .GroupBy(m => m.ReportId)
                .ToDictionary(g => g.Key, g => g.First().Reason)
            : new Dictionary<long, string?>();

        return items.Select(x =>
        {
            var key = x.Id.ToString(CultureInfo.InvariantCulture);
            latestReportByTargetId.TryGetValue(key, out var report);
            string disputeStatus = report?.Status switch
            {
                ReportStatus.Pending => "PENDING",
                ReportStatus.InReview => "IN_REVIEW",
                ReportStatus.Rejected => "REJECTED",
                ReportStatus.Accepted or ReportStatus.Resolved => "RESOLVED",
                _ => "NONE"
            };
            string? resolutionNote = report is not null && moderationNotesByReportId.TryGetValue(report.Id, out var note)
                ? note
                : null;

            return new MyReviewItemDto
            {
                ReviewId = x.Id,
                ApplicationId = x.ApplicationId,
                JobId = x.JobId,
                JobTitle = x.JobTitle,
                JobType = x.JobType,
                IsRemote = x.IsRemote,
                CompanyName = !string.IsNullOrWhiteSpace(x.CompanyName)
                    ? x.CompanyName
                    : (!string.IsNullOrWhiteSpace(x.AuthorName) ? x.AuthorName : "Nhà tuyển dụng"),
                CompanyLogoUrl = !string.IsNullOrWhiteSpace(x.CompanyLogo) ? x.CompanyLogo : x.AuthorAvatar,
                IsCompanyVerified = x.IsVerified,
                Rating = (int)x.Rating,
                Comment = x.Comment,
                CreatedAtUtc = x.CreatedAtUtc,
                IsHidden = x.IsHidden,
                DisputeStatus = disputeStatus,
                DisputeReportId = report?.Id,
                DisputeResolutionNote = resolutionNote,
                CanReport = !x.IsHidden && report is null
            };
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
