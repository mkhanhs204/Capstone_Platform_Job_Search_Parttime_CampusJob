using CampusJob.Application.Features.Locations.Commands.GeocodeAddress;
using CampusJob.Application.Features.Locations.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/locations")]
public class LocationsController : ControllerBase
{
    private readonly GeocodeAddressHandler _geocodeAddressHandler;

    public LocationsController(GeocodeAddressHandler geocodeAddressHandler)
    {
        _geocodeAddressHandler = geocodeAddressHandler;
    }

    [HttpPost("geocode")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(GeocodeResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<GeocodeResultDto>> GeocodeAddress(
        [FromBody] GeocodeAddressCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _geocodeAddressHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }
}
