using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Offers.DTOs;
using CampusJob.Application.Features.Offers.Queries.GetMyJobOffers;
using CampusJob.Application.Features.Offers.Queries.GetMyJobOfferDetail;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OffersController : ControllerBase
{
    private readonly GetMyJobOffersHandler _getMyOffersHandler;
    private readonly GetMyJobOfferDetailHandler _getDetailHandler;

    public OffersController(GetMyJobOffersHandler getMyOffersHandler, GetMyJobOfferDetailHandler getDetailHandler)
    { _getMyOffersHandler = getMyOffersHandler; _getDetailHandler = getDetailHandler; }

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

    [HttpPost]
    public IActionResult CreateOffer([FromBody] object request)
    {
        return Ok(new { Message = "Offer created placeholder" });
    }

    [HttpPost("{id:long}/accept")]
    public IActionResult AcceptOffer(long id)
    {
        return Ok(new { Id = id, Status = "Accepted" });
    }

    [HttpPost("{id:long}/reject")]
    public IActionResult RejectOffer(long id)
    {
        return Ok(new { Id = id, Status = "Rejected" });
    }
}
