using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Offers.DTOs;
using CampusJob.Application.Features.Offers.Queries.GetMyJobOffers;
using CampusJob.Application.Features.Offers.Queries.GetMyJobOfferDetail;
using CampusJob.Application.Features.Offers.Commands.RespondToJobOffer;
using CampusJob.Application.Features.ShiftPairs;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OffersController : ControllerBase
{

    private readonly GetMyJobOffersHandler _getMyOffersHandler;
    private readonly GetMyJobOfferDetailHandler _getDetailHandler;
    private readonly RespondToJobOfferHandler _respondHandler;

    public OffersController(GetMyJobOffersHandler getMyOffersHandler, GetMyJobOfferDetailHandler getDetailHandler, RespondToJobOfferHandler respondHandler)
    { _getMyOffersHandler = getMyOffersHandler; _getDetailHandler = getDetailHandler; _respondHandler = respondHandler; }

    [HttpGet("{id:long}")]
    [Authorize(Policy = "JobSeekerOnly")]
    public async Task<ActionResult<OfferDetailDto>> GetDetail(long id, CancellationToken cancellationToken)
    {
        var result = await _getDetailHandler.HandleAsync(new(id), cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("my-offers")]
    [Authorize(Policy = "JobSeekerOnly")]
    [ProducesResponseType(typeof(PaginatedResult<OfferInboxItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PaginatedResult<OfferInboxItemDto>>> GetMyOffers(
        [FromQuery] GetMyJobOffersQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _getMyOffersHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }

    [HttpPost("{id:long}/confirm")]
    [Authorize(Policy = "JobSeekerOnly")]
    [ProducesResponseType(typeof(OfferResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OfferResponseDto>> Confirm(long id, [FromBody] ConfirmJobOfferRequest request, CancellationToken cancellationToken)
    {
        var result = await _respondHandler.ConfirmAsync(id, request.ImpactVersion, cancellationToken);
        return Ok(result.Value);
    }

    [HttpPost("{id:long}/decline")]
    [Authorize(Policy = "JobSeekerOnly")]
    [ProducesResponseType(typeof(OfferResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OfferResponseDto>> Decline(long id, CancellationToken cancellationToken)
    {
        var result = await _respondHandler.DeclineAsync(id, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Đơn này đang ghép với ca nào và ca đó ra sao.</summary>
    [HttpGet("{id:long}/pair-context")]
    [Authorize(Policy = "JobSeekerOnly")]
    [ProducesResponseType(typeof(OfferPairContextDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OfferPairContextDto>> GetPairContext(long id,
        [FromServices] GetOfferPairContextHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Bật hoặc tắt nhắc trả lời lời mời ca 2.</summary>
    [HttpPut("{id:long}/reminder")]
    [Authorize(Policy = "JobSeekerOnly")]
    [ProducesResponseType(typeof(PairReminderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PairReminderDto>> SetReminder(long id, [FromBody] PairReminderRequest request,
        [FromServices] SetPairReminderHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, request, cancellationToken);
        return Ok(result.Value);
    }
}
