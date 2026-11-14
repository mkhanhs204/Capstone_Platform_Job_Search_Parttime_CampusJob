using System.Security.Claims;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Reviews.DTOs;
using CampusJob.Application.Features.Reviews.Queries.GetReviews;
using CampusJob.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/reviews")]
[Authorize]
public sealed class ReviewsController(GetReviewsHandler handler) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ReviewsResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ReviewsResponseDto>> Get(
        [FromQuery] GetReviewsQuery query,
        CancellationToken cancellationToken)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? throw new AppException(ErrorCode.AuthenticationRequired);
        var result = await handler.HandleAsync(
            query, currentUserId, User.IsInRole("MANAGER"), cancellationToken);

        return Ok(result.Value);
    }

    [HttpPatch("{id:long}/visibility")]
    [Authorize(Roles = "MANAGER,ADMIN")]
    [ProducesResponseType(typeof(ReviewDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReviewDto>> ToggleVisibility(
        [FromRoute] long id,
        [FromBody] ToggleReviewVisibilityRequest request,
        [FromServices] CampusJobDbContext db,
        CancellationToken cancellationToken)
    {
        var review = await db.Reviews
            .Include(r => r.Application)
                .ThenInclude(a => a.Job)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (review == null)
            return NotFound(new { message = "Không tìm thấy đánh giá cần cập nhật." });

        review.IsHidden = request.IsHidden;
        await db.SaveChangesAsync(cancellationToken);

        var author = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == review.RecruiterId, cancellationToken);
        var recruiter = await db.Recruiters.AsNoTracking().FirstOrDefaultAsync(r => r.Id == review.RecruiterId, cancellationToken);
        var candidate = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == review.JobSeekerId, cancellationToken);

        return Ok(new ReviewDto
        {
            Id = review.Id,
            ApplicationId = review.ApplicationId,
            JobId = review.Application?.JobId ?? 0,
            JobTitle = review.Application?.Job?.Title ?? string.Empty,
            RecruiterId = review.RecruiterId,
            RecruiterName = author == null ? null : author.FullName ?? author.Username,
            CompanyName = recruiter?.CompanyName,
            JobSeekerId = review.JobSeekerId,
            JobSeekerName = candidate == null ? null : candidate.FullName ?? candidate.Username,
            Rating = review.Rating,
            Comment = review.Comment,
            IsHidden = review.IsHidden,
            CreatedAtUtc = review.CreatedAtUtc
        });
    }
}

public sealed record ToggleReviewVisibilityRequest(bool IsHidden, string? Reason = null);

