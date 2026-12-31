using CampusJob.Application.Features.Journeys.DTOs;
using CampusJob.Application.Features.Journeys.Queries.EvaluateJourney;
using CampusJob.Application.Features.Journeys.Queries.PlanJourneyRoute;
using CampusJob.Application.Features.Journeys.Queries.SuggestSecondShift;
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

    /// <summary>
    /// Đường đi thật và thời gian dự báo cho một ca đã chọn. Tọa độ nằm trong body như API evaluate.
    /// </summary>
    [HttpPost("route-plan")]
    [AllowAnonymous]
    [EnableRateLimiting("JourneyRoutePlan")]
    [ProducesResponseType(typeof(PlanJourneyRouteResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<PlanJourneyRouteResponse>> PlanRoute(
        [FromBody] PlanJourneyRouteRequest request,
        [FromServices] PlanJourneyRouteHandler handler,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(request, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>
    /// Gợi ý ca thứ hai trong ngày. Dùng POST vì có tọa độ nhà; khách xem được nhưng không được đối chiếu lịch.
    /// </summary>
    [HttpPost("second-shift-suggestions")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SuggestSecondShiftResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<SuggestSecondShiftResponse>> SuggestSecondShift(
        [FromBody] SuggestSecondShiftRequest request,
        [FromServices] SuggestSecondShiftHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Kiểm tra từng thứ của một cặp ca. Chỉ chạy khi ứng viên bấm "Kiểm tra cả tuần".</summary>
    [HttpPost("weekly-check")]
    [AllowAnonymous]
    [EnableRateLimiting("JourneyWeeklyCheck")]
    [ProducesResponseType(typeof(WeeklyCheckResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<WeeklyCheckResponse>> WeeklyCheck(
        [FromBody] WeeklyCheckRequest request,
        [FromServices] CampusJob.Application.Features.Journeys.Queries.CheckWeeklyPair.CheckWeeklyPairHandler handler,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(request, cancellationToken);
        return Ok(result.Value);
    }
}
