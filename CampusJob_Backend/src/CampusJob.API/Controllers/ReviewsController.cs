using System.Security.Claims;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Reviews.Commands.ToggleReviewVisibility;
using CampusJob.Application.Features.Reviews.DTOs;
using CampusJob.Application.Features.Reviews.Queries.GetReviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/reviews")]
[Authorize]
public sealed class ReviewsController(
    GetReviewsHandler getReviewsHandler,
    ToggleReviewVisibilityHandler toggleReviewVisibilityHandler) : ControllerBase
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
        var result = await getReviewsHandler.HandleAsync(
            query, currentUserId, User.IsInRole("MANAGER"), cancellationToken);

        return Ok(result.Value);
    }

    [HttpPatch("{id:long}/visibility")]
    [Authorize(Roles = "MANAGER,ADMIN")]
    [ProducesResponseType(typeof(ReviewDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReviewDto>> ToggleVisibility(
        [FromRoute] long id,
        [FromBody] ToggleReviewVisibilityRequest request,
        CancellationToken cancellationToken)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? throw new AppException(ErrorCode.AuthenticationRequired);

        var canModerate = User.IsInRole("MANAGER") || User.IsInRole("ADMIN");
        var result = await toggleReviewVisibilityHandler.HandleAsync(
            new ToggleReviewVisibilityCommand(id, request.IsHidden, request.Reason),
            currentUserId,
            canModerate,
            cancellationToken);

        return Ok(result.Value);
    }
}

public sealed record ToggleReviewVisibilityRequest(bool IsHidden, string? Reason = null);
