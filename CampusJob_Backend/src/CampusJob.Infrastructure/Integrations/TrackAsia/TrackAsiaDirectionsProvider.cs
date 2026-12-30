using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Geo;
using CampusJob.Infrastructure.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Integrations.TrackAsia;

/// <summary>
/// Đường dự phòng khi không có dự báo giao thông: TrackAsia Directions v2, một tuyến, không tính theo giờ.
/// </summary>
public sealed partial class TrackAsiaDirectionsProvider : ITrafficRouteProvider
{
    public const string ProviderName = "TrackAsia";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly TrackAsiaSettings _settings;
    private readonly ILogger<TrackAsiaDirectionsProvider> _logger;
    private readonly ISystemAudit? _audit;

    public TrackAsiaDirectionsProvider(
        HttpClient httpClient,
        IOptions<TrackAsiaSettings> settings,
        ILogger<TrackAsiaDirectionsProvider> logger,
        ISystemAudit? audit = null)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _logger = logger;
        _audit = audit;
    }

    public async Task<TrafficRouteResult> GetRoutesAsync(
        TrafficRouteRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.EnsureValid();

        var key = _settings.ApiKey;
        if (string.IsNullOrWhiteSpace(key) || key is "YOUR_TRACK_ASIA_API_KEY" or "your-trackasia-api-key")
            return Failed(TrafficFallbackReason.NotConfigured);

        var baseUrl = (string.IsNullOrWhiteSpace(_settings.BaseUrl) ? "https://maps.track-asia.com" : _settings.BaseUrl).TrimEnd('/');
        var mode = request.Mode == RouteTravelMode.Walk ? "walking" : "motorcycling";
        var url = string.Create(
            CultureInfo.InvariantCulture,
            $"{baseUrl}/route/v2/directions/json?origin={request.Origin.Latitude:F6},{request.Origin.Longitude:F6}&destination={request.Destination.Latitude:F6},{request.Destination.Longitude:F6}&mode={mode}&key={Uri.EscapeDataString(key)}");

        try
        {
            using var response = await ExternalAudit.RunAsync(
                _audit,
                ProviderName,
                "Directions",
                () => _httpClient.GetAsync(url, cancellationToken),
                cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("TrackAsia Directions trả về HTTP {StatusCode}.", (int)response.StatusCode);
                return Failed(TrafficFallbackReason.ProviderError);
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return ReadRoute(body, request);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or TimeoutException or IOException)
        {
            _logger.LogWarning("Không gọi được TrackAsia Directions ({ErrorType}).", ex.GetType().Name);
            return Failed(TrafficFallbackReason.ProviderError);
        }
    }

    private TrafficRouteResult ReadRoute(string body, TrafficRouteRequest request)
    {
        DirectionsResponse? payload;
        try
        {
            payload = JsonSerializer.Deserialize<DirectionsResponse>(body, JsonOptions);
        }
        catch (JsonException)
        {
            _logger.LogWarning("Không đọc được phản hồi của TrackAsia Directions.");
            return Failed(TrafficFallbackReason.ProviderError);
        }

        if (payload?.Status is "ZERO_RESULTS" or "NOT_FOUND")
            return TrafficRouteResult.NoRoute(RouteEstimateBasis.Baseline, ProviderName);

        var route = payload?.Routes?.FirstOrDefault();
        var encoded = route?.OverviewPolyline?.Points;
        if (payload?.Status != "OK" || route?.Legs is not { Count: > 0 } legs || string.IsNullOrEmpty(encoded))
        {
            _logger.LogWarning("TrackAsia Directions không trả tuyến hợp lệ.");
            return Failed(TrafficFallbackReason.ProviderError);
        }

        var points = PolylineCodec.Decode(encoded);
        if (points.Count < 2)
            return Failed(TrafficFallbackReason.ProviderError);

        // Điểm quá xa đường (ví dụ ngoài biển) vẫn được trả "OK" kèm tuyến dài cả nghìn km.
        if (DistanceMeters(points[0], request.Origin) > TrackAsiaRouteProvider.MaxReasonableSnapMeters ||
            DistanceMeters(points[^1], request.Destination) > TrackAsiaRouteProvider.MaxReasonableSnapMeters)
            return TrafficRouteResult.NoRoute(RouteEstimateBasis.Baseline, ProviderName);

        var meters = legs.Sum(leg => leg.Distance?.Value ?? 0);
        var seconds = legs.Sum(leg => leg.Duration?.Value ?? 0);

        var steps = request.IncludeSteps
            ? legs.SelectMany(leg => leg.Steps ?? [])
                .Select(step => new TrafficRouteStep(PlainText(step.HtmlInstructions), step.Distance?.Value ?? 0))
                .Where(step => step.Text.Length > 0)
                .ToArray()
            : [];

        var result = new TrafficRoute(
            DistanceMeters: meters,
            DurationMin: Math.Max(1, (int)Math.Ceiling(seconds / 60.0)),
            FreeFlowMin: null,
            DepartAt: null,
            Polyline: encoded,
            Steps: steps);

        return new TrafficRouteResult(
            TrafficRouteStatus.Ok,
            RouteEstimateBasis.Baseline,
            [result],
            TrafficFallbackReason.None,
            ProviderName);
    }

    private static string PlainText(string? html) =>
        string.IsNullOrWhiteSpace(html)
            ? string.Empty
            : WhitespaceRegex().Replace(WebUtility.HtmlDecode(TagRegex().Replace(html, " ")), " ").Trim();

    private static double DistanceMeters((double Latitude, double Longitude) from, RoutePoint to)
    {
        const double earthRadius = 6_371_000;
        static double Radians(double degrees) => degrees * Math.PI / 180;

        var deltaLatitude = Radians(to.Latitude - from.Latitude);
        var deltaLongitude = Radians(to.Longitude - from.Longitude);
        var a = Math.Pow(Math.Sin(deltaLatitude / 2), 2)
            + Math.Cos(Radians(from.Latitude)) * Math.Cos(Radians(to.Latitude)) * Math.Pow(Math.Sin(deltaLongitude / 2), 2);
        return 2 * earthRadius * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    private static TrafficRouteResult Failed(TrafficFallbackReason reason) =>
        TrafficRouteResult.Unavailable(reason, ProviderName);

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    private sealed record DirectionsResponse(string? Status, List<DirectionsRoute>? Routes);

    private sealed record DirectionsRoute(
        List<DirectionsLeg>? Legs,
        [property: JsonPropertyName("overview_polyline")] DirectionsPolyline? OverviewPolyline);

    private sealed record DirectionsPolyline(string? Points);

    private sealed record DirectionsLeg(DirectionsValue? Distance, DirectionsValue? Duration, List<DirectionsStep>? Steps);

    private sealed record DirectionsStep(
        [property: JsonPropertyName("html_instructions")] string? HtmlInstructions,
        DirectionsValue? Distance);

    private sealed record DirectionsValue(int Value);
}
