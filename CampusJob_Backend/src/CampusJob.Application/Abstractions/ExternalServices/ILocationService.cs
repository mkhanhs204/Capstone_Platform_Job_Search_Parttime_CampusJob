using CampusJob.Application.Features.Locations.DTOs;

namespace CampusJob.Application.Abstractions.ExternalServices;

public interface ILocationService
{
    Task<(double Latitude, double Longitude)?> GeocodeAddressAsync(
        string address,
        CancellationToken cancellationToken = default);

    async Task<GeocodeResultDto?> GeocodeAddressDetailedAsync(
        string address,
        CancellationToken cancellationToken = default)
    {
        var coords = await GeocodeAddressAsync(address, cancellationToken);
        return coords is null
            ? null
            : new GeocodeResultDto(coords.Value.Latitude, coords.Value.Longitude, address, address, null);
    }

    Task<ConvertAddressResultDto?> ConvertAdminAddressAsync(
        string address,
        string migrateType = "old_to_new",
        double? latitude = null,
        double? longitude = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<ConvertAddressResultDto?>(null);

    Task<GeocodeResultDto?> ReverseGeocodeAsync(
        double latitude,
        double longitude,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<GeocodeResultDto?>(null);

    Task<double> CalculateDistanceKmAsync(
        double lat1,
        double lon1,
        double lat2,
        double lon2,
        CancellationToken cancellationToken = default);
}
