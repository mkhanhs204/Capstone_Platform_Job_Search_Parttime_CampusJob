namespace CampusJob.Application.Abstractions.ExternalServices;

public enum TrafficRouteStatus
{
    Ok = 1,
    NoRoute = 2,
    Unavailable = 3
}

public enum TrafficFallbackReason
{
    None = 0,
    NotConfigured = 1,
    DailyLimitReached = 2,
    ProviderError = 3
}

/// <summary>Yêu cầu tuyến đường một chặng. Phải có đúng một trong hai: DepartAt hoặc ArriveAt.</summary>
public sealed record TrafficRouteRequest(
    RoutePoint Origin,
    RoutePoint Destination,
    RouteTravelMode Mode,
    DateTimeOffset? DepartAt = null,
    DateTimeOffset? ArriveAt = null,
    int MaxRoutes = 3,
    bool IncludeSteps = true)
{
    public void EnsureValid()
    {
        if (DepartAt.HasValue == ArriveAt.HasValue)
            throw new ArgumentException("Cần đúng một trong hai: DepartAt hoặc ArriveAt.");
    }
}

/// <summary>DistanceMeters là quãng đường từ bước này đến bước kế tiếp; bước cuối là 0.</summary>
public sealed record TrafficRouteStep(string Text, int DistanceMeters);

public sealed record TrafficRoute(
    int DistanceMeters,
    int DurationMin,
    int? FreeFlowMin,
    DateTimeOffset? DepartAt,
    string Polyline,
    IReadOnlyList<TrafficRouteStep> Steps);

public sealed record TrafficRouteResult(
    TrafficRouteStatus Status,
    RouteEstimateBasis Basis,
    IReadOnlyList<TrafficRoute> Routes,
    TrafficFallbackReason FallbackReason,
    string Provider)
{
    public static TrafficRouteResult Unavailable(TrafficFallbackReason reason, string provider) =>
        new(TrafficRouteStatus.Unavailable, RouteEstimateBasis.Unknown, [], reason, provider);

    public static TrafficRouteResult NoRoute(RouteEstimateBasis basis, string provider) =>
        new(TrafficRouteStatus.NoRoute, basis, [], TrafficFallbackReason.None, provider);
}

public interface ITrafficRouteProvider
{
    Task<TrafficRouteResult> GetRoutesAsync(TrafficRouteRequest request, CancellationToken cancellationToken = default);
}
