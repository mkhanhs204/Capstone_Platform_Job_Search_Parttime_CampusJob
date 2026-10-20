using System.Security.Claims;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Reviews.DTOs;
using CampusJob.Application.Features.Reviews.Queries.GetReviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/reviews")]
[Authorize(Roles = "MANAGER")]
public sealed class ReviewsController(GetReviewsHandler handler) : ControllerBase
{
    /// <summary>View all ratings and reviews, including hidden reviews, as a manager.</summary>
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
}
