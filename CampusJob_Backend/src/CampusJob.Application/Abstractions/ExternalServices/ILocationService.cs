namespace CampusJob.Application.Abstractions.ExternalServices;

public interface ILocationService
{
    Task<(double Latitude, double Longitude)?> GeocodeAddressAsync(string address, CancellationToken cancellationToken = default);
    Task<double> CalculateDistanceKmAsync(double lat1, double lon1, double lat2, double lon2, CancellationToken cancellationToken = default);
}
