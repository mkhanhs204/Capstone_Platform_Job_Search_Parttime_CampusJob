using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.Locations.DTOs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Infrastructure.Logging;
using System.Diagnostics;

namespace CampusJob.Infrastructure.Integrations.TrackAsia;

public class TrackAsiaLocationService : ILocationService
{
    private readonly HttpClient _httpClient;
    private readonly string _baseUrl;
    private readonly string? _apiKey;
    private readonly bool _newAdmin;
    private readonly bool _includeOldAdmin;
    private readonly ILogger<TrackAsiaLocationService> _logger;
    private readonly ISystemAudit? _audit;

    [ActivatorUtilitiesConstructor]
    public TrackAsiaLocationService(
        HttpClient httpClient,
        IOptions<TrackAsiaSettings> settings,
        ILogger<TrackAsiaLocationService> logger,
        ISystemAudit? audit = null)
    {
        _httpClient = httpClient;
        var cfg = settings.Value;
        _baseUrl = (string.IsNullOrWhiteSpace(cfg.BaseUrl) ? "https://maps.track-asia.com" : cfg.BaseUrl).TrimEnd('/');
        _apiKey = cfg.ApiKey;
        _newAdmin = cfg.NewAdmin;
        _includeOldAdmin = cfg.IncludeOldAdmin;
        _logger = logger;
        _audit = audit;
    }

    public TrackAsiaLocationService(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<TrackAsiaLocationService> logger,
        ISystemAudit? audit = null)
    {
        _httpClient = httpClient;
        _baseUrl = (configuration["TrackAsia:BaseUrl"] ?? "https://maps.track-asia.com").TrimEnd('/');
        _apiKey = configuration["TrackAsia:ApiKey"];
        _newAdmin = configuration.GetValue("TrackAsia:NewAdmin", true);
        _includeOldAdmin = configuration.GetValue("TrackAsia:IncludeOldAdmin", true);
        _logger = logger;
        _audit = audit;
    }

    public async Task<(double Latitude, double Longitude)?> GeocodeAddressAsync(
        string address,
        CancellationToken cancellationToken = default)
    {
        var detailed = await GeocodeAddressDetailedAsync(address, cancellationToken);
        if (detailed is null)
            return null;

        return (detailed.Latitude, detailed.Longitude);
    }

    public async Task<GeocodeResultDto?> GeocodeAddressDetailedAsync(
        string address,
        CancellationToken cancellationToken = default)
    {
        var watch = Stopwatch.StartNew();
        if (string.IsNullOrWhiteSpace(address))
            return null;

        var trimmedAddress = address.Trim();

        // Fallback an toàn cho môi trường test offline khi chưa cấu hình API key
        if (string.IsNullOrWhiteSpace(_apiKey) || _apiKey == "YOUR_TRACK_ASIA_API_KEY")
        {
            await ExternalAudit.FailureAsync(_audit, "TrackAsia", "Geocode", "NOT_CONFIGURED", watch.ElapsedMilliseconds, attempt: 0);
            _logger.LogWarning("TrackAsia API key is not configured. Falling back to default HCMC coordinates.");
            return new GeocodeResultDto(
                Latitude: 10.77099,
                Longitude: 106.68111,
                InputAddress: trimmedAddress,
                FormattedAddress: "86 Đường Cao Thắng, Phường Bàn Cờ, Thành phố Hồ Chí Minh",
                OldFormattedAddress: "86 Đường Cao Thắng, Phường 4, Quận 3, Thành phố Hồ Chí Minh",
                IsFallback: true
            );
        }

        try
        {
            var newAdminParam = _newAdmin ? "true" : "false";
            var includeOldAdminParam = (_newAdmin && _includeOldAdmin) ? "&include_old_admin=true" : string.Empty;
            var url = $"{_baseUrl}/api/v2/geocode/json?address={Uri.EscapeDataString(trimmedAddress)}&key={Uri.EscapeDataString(_apiKey)}&new_admin={newAdminParam}{includeOldAdminParam}&size=1";

            var response = await ExternalAudit.RunAsync(_audit, "TrackAsia", "Geocode",
                () => _httpClient.GetFromJsonAsync<TrackAsiaGeocodeResponse>(url, cancellationToken), cancellationToken);
            if (response?.Status == "OK" && response.Results.Count > 0)
            {
                var first = response.Results[0];
                var loc = first.Geometry.Location;
                return new GeocodeResultDto(
                    Latitude: loc.Lat,
                    Longitude: loc.Lng,
                    InputAddress: trimmedAddress,
                    FormattedAddress: string.IsNullOrWhiteSpace(first.FormattedAddress) ? trimmedAddress : first.FormattedAddress,
                    OldFormattedAddress: string.IsNullOrWhiteSpace(first.OldFormattedAddress) ? null : first.OldFormattedAddress,
                    IsFallback: false
                );
            }

            _logger.LogWarning("TrackAsia Geocoding v2 returned status '{Status}' for address '{Address}'", response?.Status, trimmedAddress);
            await ExternalAudit.FailureAsync(_audit, "TrackAsia", "Geocode", response?.Status ?? "EMPTY_RESPONSE", watch.ElapsedMilliseconds);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while calling TrackAsia Geocoding v2 API for address '{Address}'", trimmedAddress);
            return null;
        }
    }

    public async Task<ConvertAddressResultDto?> ConvertAdminAddressAsync(
        string address,
        string migrateType = "old_to_new",
        double? latitude = null,
        double? longitude = null,
        CancellationToken cancellationToken = default)
    {
        var watch = Stopwatch.StartNew();
        if (string.IsNullOrWhiteSpace(address))
            return null;

        var trimmedAddress = address.Trim();
        var normalizedMigrateType = string.Equals(migrateType?.Trim(), "new_to_old", StringComparison.OrdinalIgnoreCase)
            ? "new_to_old"
            : "old_to_new";

        if (string.IsNullOrWhiteSpace(_apiKey) || _apiKey == "YOUR_TRACK_ASIA_API_KEY")
        {
            await ExternalAudit.FailureAsync(_audit, "TrackAsia", "ConvertAddress", "NOT_CONFIGURED", watch.ElapsedMilliseconds, attempt: 0);
            _logger.LogWarning("TrackAsia API key is not configured. Returning input address for conversion fallback.");
            return new ConvertAddressResultDto(trimmedAddress, trimmedAddress, normalizedMigrateType);
        }

        try
        {
            var latLngParam = string.Empty;
            if (latitude.HasValue && longitude.HasValue)
            {
                var latStr = latitude.Value.ToString(CultureInfo.InvariantCulture);
                var lngStr = longitude.Value.ToString(CultureInfo.InvariantCulture);
                latLngParam = $"&latlng={Uri.EscapeDataString($"{latStr},{lngStr}")}";
            }

            var url = $"{_baseUrl}/api/v2/place/convert/json?text={Uri.EscapeDataString(trimmedAddress)}&migrate_type={normalizedMigrateType}{latLngParam}&key={Uri.EscapeDataString(_apiKey)}";

            var response = await ExternalAudit.RunAsync(_audit, "TrackAsia", "ConvertAddress",
                () => _httpClient.GetFromJsonAsync<TrackAsiaConvertResponse>(url, cancellationToken), cancellationToken);
            if (response?.Status == "OK" && response.Results.Count > 0)
            {
                var first = response.Results[0];
                return new ConvertAddressResultDto(
                    InputAddress: trimmedAddress,
                    ConvertedAddress: string.IsNullOrWhiteSpace(first.FormattedAddress) ? trimmedAddress : first.FormattedAddress,
                    MigrateType: string.IsNullOrWhiteSpace(first.MigrateType) ? normalizedMigrateType : first.MigrateType
                );
            }

            _logger.LogWarning("TrackAsia Convert v2 returned status '{Status}' for address '{Address}'", response?.Status, trimmedAddress);
            await ExternalAudit.FailureAsync(_audit, "TrackAsia", "ConvertAddress", response?.Status ?? "EMPTY_RESPONSE", watch.ElapsedMilliseconds);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while calling TrackAsia Convert v2 API for address '{Address}'", trimmedAddress);
            return null;
        }
    }

    public async Task<GeocodeResultDto?> ReverseGeocodeAsync(
        double latitude,
        double longitude,
        CancellationToken cancellationToken = default)
    {
        var watch = Stopwatch.StartNew();
        if (double.IsNaN(latitude) || double.IsInfinity(latitude) || latitude is < -90 or > 90 ||
            double.IsNaN(longitude) || double.IsInfinity(longitude) || longitude is < -180 or > 180)
        {
            return null;
        }

        var latStr = latitude.ToString(CultureInfo.InvariantCulture);
        var lngStr = longitude.ToString(CultureInfo.InvariantCulture);
        var inputCoords = $"{latStr},{lngStr}";

        if (string.IsNullOrWhiteSpace(_apiKey) || _apiKey == "YOUR_TRACK_ASIA_API_KEY")
        {
            await ExternalAudit.FailureAsync(_audit, "TrackAsia", "ReverseGeocode", "NOT_CONFIGURED", watch.ElapsedMilliseconds, attempt: 0);
            _logger.LogWarning("TrackAsia API key is not configured. Returning coordinate fallback for reverse geocoding.");
            return new GeocodeResultDto(
                Latitude: latitude,
                Longitude: longitude,
                InputAddress: inputCoords,
                FormattedAddress: "86 Đường Cao Thắng, Phường Bàn Cờ, Thành phố Hồ Chí Minh",
                OldFormattedAddress: "86 Đường Cao Thắng, Phường 4, Quận 3, Thành phố Hồ Chí Minh",
                IsFallback: true
            );
        }

        try
        {
            var newAdminParam = _newAdmin ? "true" : "false";
            var includeOldAdminParam = (_newAdmin && _includeOldAdmin) ? "&include_old_admin=true" : string.Empty;
            var url = $"{_baseUrl}/api/v2/geocode/json?latlng={Uri.EscapeDataString(inputCoords)}&key={Uri.EscapeDataString(_apiKey)}&new_admin={newAdminParam}{includeOldAdminParam}&size=1";

            var response = await ExternalAudit.RunAsync(_audit, "TrackAsia", "ReverseGeocode",
                () => _httpClient.GetFromJsonAsync<TrackAsiaGeocodeResponse>(url, cancellationToken), cancellationToken);
            if (response?.Status == "OK" && response.Results.Count > 0)
            {
                var first = response.Results[0];
                if (!string.IsNullOrWhiteSpace(first.FormattedAddress))
                {
                    return new GeocodeResultDto(
                        Latitude: latitude,
                        Longitude: longitude,
                        InputAddress: inputCoords,
                        FormattedAddress: first.FormattedAddress.Trim(),
                        OldFormattedAddress: string.IsNullOrWhiteSpace(first.OldFormattedAddress) ? null : first.OldFormattedAddress.Trim(),
                        IsFallback: false
                    );
                }
            }

            _logger.LogWarning("TrackAsia Reverse Geocoding v2 returned status '{Status}' for coordinates '{Coords}'", response?.Status, inputCoords);
            await ExternalAudit.FailureAsync(_audit, "TrackAsia", "ReverseGeocode", response?.Status ?? "EMPTY_RESPONSE", watch.ElapsedMilliseconds);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while calling TrackAsia Reverse Geocoding v2 API for coordinates '{Coords}'", inputCoords);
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

    private sealed class TrackAsiaGeocodeResponse
    {
        [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
        [JsonPropertyName("results")] public List<TrackAsiaGeocodeResult> Results { get; set; } = new();
    }

    private sealed class TrackAsiaGeocodeResult
    {
        [JsonPropertyName("geometry")] public TrackAsiaGeocodeGeometry Geometry { get; set; } = new();
        [JsonPropertyName("formatted_address")] public string? FormattedAddress { get; set; }
        [JsonPropertyName("old_formatted_address")] public string? OldFormattedAddress { get; set; }
    }

    private sealed class TrackAsiaGeocodeGeometry
    {
        [JsonPropertyName("location")] public TrackAsiaLatLng Location { get; set; } = new();
    }

    private sealed class TrackAsiaLatLng
    {
        [JsonPropertyName("lat")] public double Lat { get; set; }
        [JsonPropertyName("lng")] public double Lng { get; set; }
    }

    private sealed class TrackAsiaConvertResponse
    {
        [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
        [JsonPropertyName("results")] public List<TrackAsiaConvertResult> Results { get; set; } = new();
    }

    private sealed class TrackAsiaConvertResult
    {
        [JsonPropertyName("formatted_address")] public string? FormattedAddress { get; set; }
        [JsonPropertyName("migrate_type")] public string? MigrateType { get; set; }
    }
}
