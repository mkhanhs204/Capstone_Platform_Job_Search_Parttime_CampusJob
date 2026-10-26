using System.Net.Http.Json;
using System.Text.Json.Serialization;
using CampusJob.Application.Abstractions.ExternalServices;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.Integrations.GoogleMaps;

public class GoogleMapsLocationService : ILocationService
{
    private readonly HttpClient _httpClient;
    private readonly string? _apiKey;
    private readonly ILogger<GoogleMapsLocationService> _logger;

    public GoogleMapsLocationService(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<GoogleMapsLocationService> logger)
    {
        _httpClient = httpClient;
        _apiKey = configuration["GoogleMaps:ApiKey"];
        _logger = logger;
    }

    public async Task<(double Latitude, double Longitude)?> GeocodeAddressAsync(
        string address,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(address))
            return null;

        // Nếu chưa cấu hình API key, trả về tọa độ trung tâm Quận 3, TP.HCM làm fallback kiểm thử
        if (string.IsNullOrWhiteSpace(_apiKey) || _apiKey == "YOUR_GOOGLE_MAPS_API_KEY")
        {
            _logger.LogWarning("Google Maps API key is not configured. Falling back to default HCMC coordinates.");
            return (10.7721, 106.6800); // 86 Cao Thắng, Quận 3, TP.HCM
        }

        try
        {
            var url = $"https://maps.googleapis.com/maps/api/geocode/json?address={Uri.EscapeDataString(address)}&key={_apiKey}";
            var response = await _httpClient.GetFromJsonAsync<GoogleGeocodeResponse>(url, cancellationToken);

            if (response?.Status == "OK" && response.Results.Count > 0)
            {
                var loc = response.Results[0].Geometry.Location;
                return (loc.Lat, loc.Lng);
            }

            _logger.LogWarning("Geocoding failed for address: '{Address}', status: {Status}", address, response?.Status);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while calling Google Geocoding API for address '{Address}'", address);
            return null;
        }
    }

    public Task<double> CalculateDistanceKmAsync(
        double lat1,
        double lon1,
        double lat2,
        double lon2,
        CancellationToken cancellationToken = default)
    {
        const double earthRadiusKm = 6371.0;
        var dLat = DegreesToRadians(lat2 - lat1);
        var dLon = DegreesToRadians(lon2 - lon1);

        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(DegreesToRadians(lat1)) * Math.Cos(DegreesToRadians(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return Task.FromResult(earthRadiusKm * c);
    }

    private static double DegreesToRadians(double deg) => deg * (Math.PI / 180.0);

    private sealed class GoogleGeocodeResponse
    {
        [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
        [JsonPropertyName("results")] public List<GeocodeResult> Results { get; set; } = new();
    }

    private sealed class GeocodeResult
    {
        [JsonPropertyName("geometry")] public GeocodeGeometry Geometry { get; set; } = new();
        [JsonPropertyName("formatted_address")] public string FormattedAddress { get; set; } = string.Empty;
    }

    private sealed class GeocodeGeometry
    {
        [JsonPropertyName("location")] public GeocodeLatLng Location { get; set; } = new();
    }

    private sealed class GeocodeLatLng
    {
        [JsonPropertyName("lat")] public double Lat { get; set; }
        [JsonPropertyName("lng")] public double Lng { get; set; }
    }
}
