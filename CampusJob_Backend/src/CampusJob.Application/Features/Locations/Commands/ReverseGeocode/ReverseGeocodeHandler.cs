using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Locations.DTOs;

namespace CampusJob.Application.Features.Locations.Commands.ReverseGeocode;

public record ReverseGeocodeCommand(double Latitude, double Longitude);

public class ReverseGeocodeHandler
{
    private readonly ILocationService _locationService;

    public ReverseGeocodeHandler(ILocationService locationService)
    {
        _locationService = locationService;
    }

    public async Task<Result<GeocodeResultDto>> HandleAsync(
        ReverseGeocodeCommand command,
        CancellationToken cancellationToken = default)
    {
        if (double.IsNaN(command.Latitude) || double.IsInfinity(command.Latitude) ||
            command.Latitude is < -90 or > 90)
        {
            throw new ValidationException(nameof(command.Latitude), "Vĩ độ phải nằm trong khoảng từ -90 đến 90.");
        }

        if (double.IsNaN(command.Longitude) || double.IsInfinity(command.Longitude) ||
            command.Longitude is < -180 or > 180)
        {
            throw new ValidationException(nameof(command.Longitude), "Kinh độ phải nằm trong khoảng từ -180 đến 180.");
        }

        var result = await _locationService.ReverseGeocodeAsync(
            command.Latitude,
            command.Longitude,
            cancellationToken);

        if (result is null)
            throw new AppException(ErrorCode.GeocodingFailed);

        return Result<GeocodeResultDto>.Success(result);
    }
}
