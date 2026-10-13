using CampusJob.Application.Abstractions.ExternalServices;

namespace CampusJob.Infrastructure.Integrations.GoogleMaps;

public class GoogleMapsLocationService : ILocationService
{
    public Task<(double Latitude, double Longitude)?> GeocodeAddressAsync(string address, CancellationToken cancellationToken = default)
    {
        // Placeholder for Google Geocoding API
        return Task.FromResult<(double Latitude, double Longitude)?>((10.762622, 106.660172)); // Example HCMC
    }

    public Task<double> CalculateDistanceKmAsync(double lat1, double lon1, double lat2, double lon2, CancellationToken cancellationToken = default)
    {
        // Placeholder or Google Distance Matrix API
        const double earthRadiusKm = 6371.0;
        var dLat = (lat2 - lat1) * (Math.PI / 180);
        var dLon = (lon2 - lon1) * (Math.PI / 180);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1 * (Math.PI / 180)) * Math.Cos(lat2 * (Math.PI / 180)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return Task.FromResult(earthRadiusKm * c);
    }
}
