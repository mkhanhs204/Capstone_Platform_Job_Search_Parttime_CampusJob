using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Locations.DTOs;

namespace CampusJob.Application.Features.Locations.Commands.ConvertAddress;

public record ConvertAddressCommand(
    string Address,
    string MigrateType = "old_to_new",
    double? Latitude = null,
    double? Longitude = null
);

public class ConvertAddressHandler
{
    private readonly ILocationService _locationService;

    public ConvertAddressHandler(ILocationService locationService)
    {
        _locationService = locationService;
    }

    public async Task<Result<ConvertAddressResultDto>> HandleAsync(
        ConvertAddressCommand command,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.Address))
            throw new AppException(ErrorCode.AddressRequired);

        var converted = await _locationService.ConvertAdminAddressAsync(
            command.Address.Trim(),
            command.MigrateType,
            command.Latitude,
            command.Longitude,
            cancellationToken);

        if (converted is null)
            throw new AppException(ErrorCode.GeocodingFailed);

        return Result<ConvertAddressResultDto>.Success(converted);
    }
}
