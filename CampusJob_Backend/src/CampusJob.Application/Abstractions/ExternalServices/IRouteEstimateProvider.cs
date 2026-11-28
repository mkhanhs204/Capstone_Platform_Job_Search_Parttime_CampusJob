namespace CampusJob.Application.Abstractions.ExternalServices;

public enum RouteTravelMode
{
    Moto = 1,
    Walk = 2
}

public enum RouteEstimateBasis
{
    Baseline = 1,
    Forecast = 2,
    LiveTraffic = 3,
    Unknown = 4
}

public enum RouteLegStatus
{
    Ok = 1,
    NoRoute = 2,
    RouteUnavailable = 3,
    NotEvaluatedLimitReached = 4
}

public sealed record RoutePoint(double Latitude, double Longitude, bool IsPrivate = false);

public sealed record RouteLegEstimate(
    RouteLegStatus Status,
    int? DurationMin,
    int? DurationLowMin,
    int? DurationHighMin,
    int? DistanceMeters,
    RouteEstimateBasis Basis,
    string Provider,
    DateTime CalculatedAtUtc,
    string? QualityReason = null,
    bool FromCache = false)
{
    public static RouteLegEstimate BaselineOk(
        int durationMin,
        int? distanceMeters,
        string provider,
        DateTime calculatedAtUtc,
        bool fromCache = false) =>
        new(
            Status: RouteLegStatus.Ok,
            DurationMin: durationMin,
            DurationLowMin: durationMin,
            DurationHighMin: durationMin,
            DistanceMeters: distanceMeters,
            Basis: RouteEstimateBasis.Baseline,
            Provider: provider,
            CalculatedAtUtc: calculatedAtUtc,
            QualityReason: null,
            FromCache: fromCache);

    public static RouteLegEstimate NoRoute(
        string provider,
        DateTime calculatedAtUtc,
        string? reason = null,
        bool fromCache = false) =>
        new(
            Status: RouteLegStatus.NoRoute,
            DurationMin: null,
            DurationLowMin: null,
            DurationHighMin: null,
            DistanceMeters: null,
            Basis: RouteEstimateBasis.Unknown,
            Provider: provider,
            CalculatedAtUtc: calculatedAtUtc,
            QualityReason: reason ?? "Không tìm được tuyến phù hợp cho phương tiện này.",
            FromCache: fromCache);

    public static RouteLegEstimate Unavailable(
        string provider,
        DateTime calculatedAtUtc,
        string? reason = null) =>
        new(
            Status: RouteLegStatus.RouteUnavailable,
            DurationMin: null,
            DurationLowMin: null,
            DurationHighMin: null,
            DistanceMeters: null,
            Basis: RouteEstimateBasis.Unknown,
            Provider: provider,
            CalculatedAtUtc: calculatedAtUtc,
            QualityReason: reason ?? "Chưa tính được thời gian di chuyển.",
            FromCache: false);

    public static RouteLegEstimate LimitReached(
        DateTime calculatedAtUtc,
        int maxElements) =>
        new(
            Status: RouteLegStatus.NotEvaluatedLimitReached,
            DurationMin: null,
            DurationLowMin: null,
            DurationHighMin: null,
            DistanceMeters: null,
            Basis: RouteEstimateBasis.Unknown,
            Provider: "campusjob-limit",
            CalculatedAtUtc: calculatedAtUtc,
            QualityReason: $"Vượt giới hạn {maxElements} địa điểm duy nhất trong một lượt tính.",
            FromCache: false);
}

public interface IRouteEstimateProvider
{
    /// <summary>
    /// Ước tính 1 chiều từ 1 điểm xuất phát tới N điểm đích (sources=0&amp;destinations=1;2;...;N).
    /// </summary>
    Task<IReadOnlyList<RouteLegEstimate>> EstimateOneToManyAsync(
        RoutePoint origin,
        IReadOnlyList<RoutePoint> destinations,
        RouteTravelMode mode,
        DateTimeOffset departAt,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Ước tính 1 chiều từ N điểm xuất phát về 1 điểm đích (sources=0;1;...;N-1&amp;destinations=N).
    /// </summary>
    Task<IReadOnlyList<RouteLegEstimate>> EstimateManyToOneAsync(
        IReadOnlyList<RoutePoint> origins,
        RoutePoint destination,
        RouteTravelMode mode,
        DateTimeOffset departAt,
        CancellationToken cancellationToken = default);
}
