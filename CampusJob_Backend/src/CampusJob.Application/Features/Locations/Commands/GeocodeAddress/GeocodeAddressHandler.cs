using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Locations.DTOs;

namespace CampusJob.Application.Features.Locations.Commands.GeocodeAddress;

public record GeocodeAddressCommand(string Address);

public class GeocodeAddressHandler
{
    private readonly ILocationService _locationService;

    public GeocodeAddressHandler(ILocationService locationService)
    {
        _locationService = locationService;
    }

    public async Task<Result<GeocodeResultDto>> HandleAsync(
        GeocodeAddressCommand command,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.Address))
            throw new AppException(ErrorCode.AddressRequired);

        var coords = await _locationService.GeocodeAddressAsync(command.Address.Trim(), cancellationToken);
        if (coords is null)
            throw new AppException(ErrorCode.GeocodingFailed);

        var dto = new GeocodeResultDto(coords.Value.Latitude, coords.Value.Longitude, command.Address.Trim());
        return Result<GeocodeResultDto>.Success(dto);
    }
}
