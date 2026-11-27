using CampusJob.Application.Features.Locations.Commands.ConvertAddress;
using CampusJob.Application.Features.Locations.Commands.GeocodeAddress;
using CampusJob.Application.Features.Locations.Commands.ReverseGeocode;
using CampusJob.Application.Features.Locations.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/locations")]
[EnableRateLimiting("MapDiscovery")]
public class LocationsController : ControllerBase
{
    private readonly GeocodeAddressHandler _geocodeAddressHandler;
    private readonly ConvertAddressHandler _convertAddressHandler;
    private readonly ReverseGeocodeHandler _reverseGeocodeHandler;

    public LocationsController(
        GeocodeAddressHandler geocodeAddressHandler,
        ConvertAddressHandler convertAddressHandler = null!,
        ReverseGeocodeHandler reverseGeocodeHandler = null!)
    {
        _geocodeAddressHandler = geocodeAddressHandler;
        _convertAddressHandler = convertAddressHandler;
        _reverseGeocodeHandler = reverseGeocodeHandler;
    }

    /// <summary>
    /// Chuyển đổi địa chỉ văn bản sang tọa độ địa lý (Latitude, Longitude) qua TrackAsia API v2.
    /// Hỗ trợ song song địa giới hành chính mới 34 tỉnh (new_admin=true) và địa giới cũ 64 tỉnh (include_old_admin=true).
    /// </summary>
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

    /// <summary>
    /// Chuyển đổi tọa độ địa lý (Latitude, Longitude) sang địa chỉ văn bản qua TrackAsia API v2 (Reverse Geocoding).
    /// </summary>
    [HttpPost("reverse-geocode")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(GeocodeResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<GeocodeResultDto>> ReverseGeocode(
        [FromBody] ReverseGeocodeCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _reverseGeocodeHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>
    /// Chuyển đổi địa chỉ hành chính cũ (64 tỉnh) sang địa giới hành chính mới (34 tỉnh) và ngược lại qua TrackAsia Convert API v2.
    /// </summary>
    [HttpPost("convert-admin")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ConvertAddressResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ConvertAddressResultDto>> ConvertAdminAddress(
        [FromBody] ConvertAddressCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _convertAddressHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }
}
