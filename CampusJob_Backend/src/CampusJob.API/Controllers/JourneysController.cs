using CampusJob.Application.Features.Journeys.DTOs;
using CampusJob.Application.Features.Journeys.Queries.EvaluateJourney;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/journeys")]
[EnableRateLimiting("JourneyEvaluate")]
public sealed class JourneysController : ControllerBase
{
    private readonly EvaluateJourneyHandler _evaluateHandler;

    public JourneysController(EvaluateJourneyHandler evaluateHandler)
    {
        _evaluateHandler = evaluateHandler;
    }

    /// <summary>
    /// Đánh giá giờ tới ca và chặng sau ca nếu người dùng chọn điểm đến.
    /// Nhận tọa độ trong body POST để không đưa tọa độ cá nhân lên URL hay log truy cập.
    /// </summary>
    [HttpPost("evaluate")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(EvaluateJourneyResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<EvaluateJourneyResponse>> Evaluate(
        [FromBody] EvaluateJourneyRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await _evaluateHandler.HandleAsync(request, cancellationToken);
        return Ok(result.Value);
    }
}
