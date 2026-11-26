using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using CampusJob.Application.Abstractions.Caching;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Infrastructure.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Integrations.TrackAsia;

/// <summary>
/// Adapter gọi TrackAsia Distance Matrix v1 (moto / walk) tuân thủ BR-JMAP-07 &amp; BR-JMAP-08:
/// - Truyền tường minh sources &amp; destinations để chỉ tính đúng N phần tử (tránh ma trận vuông (N+1)^2).
/// - Không truyền fallback_speed và KHÔNG bao giờ chia khoảng cách đường chim bay làm thời gian tuyến.
/// - Tách bạch NO_ROUTE (không có đường) và ROUTE_UNAVAILABLE (timeout / lỗi mạng / thiếu khóa).
/// - Cache ngắn theo ô lưới ~165m (0.0015 độ) qua ICacheService và ghi audit qua ExternalAudit mà không log tọa độ thô.
/// </summary>
public sealed class TrackAsiaRouteProvider : IRouteEstimateProvider
{
    public const string ProviderName = "trackasia";
    public const double CacheGridCellDegrees = 0.0015; // ~166.8m vĩ độ, ~155m kinh độ tại Việt Nam
    public const double MaxReasonableSnapMeters = 5000.0;

    private readonly HttpClient _httpClient;
    private readonly string _baseUrl;
    private readonly string? _apiKey;
    private readonly TimeSpan _cacheTtl;
    private readonly ICacheService? _cache;
    private readonly IClock _clock;
    private readonly ILogger<TrackAsiaRouteProvider> _logger;
    private readonly ISystemAudit? _audit;

    public TrackAsiaRouteProvider(
        HttpClient httpClient,
        IOptions<TrackAsiaSettings> settings,
        IClock clock,
        ILogger<TrackAsiaRouteProvider> logger,
        ICacheService? cache = null,
        ISystemAudit? audit = null)
    {
        _httpClient = httpClient;
        var cfg = settings.Value;
        _baseUrl = (string.IsNullOrWhiteSpace(cfg.BaseUrl) ? "https://maps.track-asia.com" : cfg.BaseUrl).TrimEnd('/');
        _apiKey = cfg.ApiKey;
        var cacheMinutes = cfg.RouteCacheMinutes > 0 ? cfg.RouteCacheMinutes : 15;
        _cacheTtl = TimeSpan.FromMinutes(cacheMinutes);
        _cache = cache;
        _clock = clock;
        _logger = logger;
        _audit = audit;
    }

    public static string MapProfile(RouteTravelMode mode) => mode switch
    {
        RouteTravelMode.Walk => "walk",
        _ => "moto"
    };

    /// <summary>
    /// Khóa ô lưới ~165m cho cặp điểm (origin -> destination) để cache ngắn hạn và không lộ tọa độ chính xác.
    /// </summary>
    public static string BuildGridCacheKey(RoutePoint source, RoutePoint destination, RouteTravelMode mode)
    {
        var profile = MapProfile(mode);
        var sLat = (long)Math.Floor(source.Latitude / CacheGridCellDegrees);
        var sLng = (long)Math.Floor(source.Longitude / CacheGridCellDegrees);
        var dLat = (long)Math.Floor(destination.Latitude / CacheGridCellDegrees);
        var dLng = (long)Math.Floor(destination.Longitude / CacheGridCellDegrees);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"route:ta:v1:{profile}:{sLat}_{sLng}:{dLat}_{dLng}");
    }

    /// <summary>
    /// Xây dựng đường dẫn gọi TrackAsia Distance Matrix v1 chuẩn OSRM (lng,lat), KHÔNG truyền fallback_speed.
    /// </summary>
    public static string BuildDistanceMatrixUrl(
        string baseUrl,
        RouteTravelMode mode,
        IReadOnlyList<RoutePoint> orderedPoints,
        IReadOnlyList<int> sourceIndices,
        IReadOnlyList<int> destinationIndices,
        string apiKey)
    {
        var profile = MapProfile(mode);
        var coordSegment = string.Join(
            ';',
            orderedPoints.Select(p => string.Create(
                CultureInfo.InvariantCulture,
                $"{p.Longitude:0.######},{p.Latitude:0.######}")));

        var sourcesParam = string.Join(';', sourceIndices.Select(i => i.ToString(CultureInfo.InvariantCulture)));
        var destinationsParam = string.Join(';', destinationIndices.Select(i => i.ToString(CultureInfo.InvariantCulture)));

        return $"{baseUrl.TrimEnd('/')}/distance-matrix/v1/{profile}/{coordSegment}?sources={sourcesParam}&destinations={destinationsParam}&annotations=duration,distance&key={Uri.EscapeDataString(apiKey)}";
    }

    public Task<IReadOnlyList<RouteLegEstimate>> EstimateOneToManyAsync(
        RoutePoint origin,
        IReadOnlyList<RoutePoint> destinations,
        RouteTravelMode mode,
        DateTimeOffset departAt,
        CancellationToken cancellationToken = default)
    {
        if (destinations is null || destinations.Count == 0)
            return Task.FromResult<IReadOnlyList<RouteLegEstimate>>([]);

        return ExecuteMatrixAsync(
            anchor: origin,
            peers: destinations,
            oneToMany: true,
            mode: mode,
            cancellationToken: cancellationToken);
    }

    public Task<IReadOnlyList<RouteLegEstimate>> EstimateManyToOneAsync(
        IReadOnlyList<RoutePoint> origins,
        RoutePoint destination,
        RouteTravelMode mode,
        DateTimeOffset departAt,
        CancellationToken cancellationToken = default)
    {
        if (origins is null || origins.Count == 0)
            return Task.FromResult<IReadOnlyList<RouteLegEstimate>>([]);

        return ExecuteMatrixAsync(
            anchor: destination,
            peers: origins,
            oneToMany: false,
            mode: mode,
            cancellationToken: cancellationToken);
    }

    private async Task<IReadOnlyList<RouteLegEstimate>> ExecuteMatrixAsync(
        RoutePoint anchor,
        IReadOnlyList<RoutePoint> peers,
        bool oneToMany,
        RouteTravelMode mode,
        CancellationToken cancellationToken)
    {
        var nowUtc = _clock.UtcNow;
        var results = new RouteLegEstimate?[peers.Count];

        // Chỉ đọc và ghi cache ô lưới cho các cặp điểm không chứa tọa độ riêng tư.
        var missesByCacheKey = new Dictionary<string, (RoutePoint Representative, List<int> TargetIndices, bool Cacheable)>(StringComparer.Ordinal);

        for (var i = 0; i < peers.Count; i++)
        {
            var src = oneToMany ? anchor : peers[i];
            var dst = oneToMany ? peers[i] : anchor;

            if (!IsValidCoordinate(src) || !IsValidCoordinate(dst))
            {
                results[i] = RouteLegEstimate.NoRoute(ProviderName, nowUtc, "Tọa độ không hợp lệ để định tuyến.");
                continue;
            }

            var cacheable = !src.IsPrivate && !dst.IsPrivate;
            var cacheKey = cacheable ? BuildGridCacheKey(src, dst, mode) : $"private:{i}";
            var cached = cacheable ? await TryReadCacheAsync(cacheKey, cancellationToken).ConfigureAwait(false) : null;
            if (cached is not null)
            {
                results[i] = cached.ToEstimate(nowUtc);
                continue;
            }

            if (!missesByCacheKey.TryGetValue(cacheKey, out var bucket))
            {
                bucket = (peers[i], new List<int>(), cacheable);
                missesByCacheKey[cacheKey] = bucket;
            }
            bucket.TargetIndices.Add(i);
        }

        if (missesByCacheKey.Count == 0)
        {
            return FinalizeResults(results, nowUtc);
        }

        // 2. Kiểm tra khóa API (nếu thiếu -> ROUTE_UNAVAILABLE, tuyệt đối KHÔNG bịa bằng Haversine)
        if (string.IsNullOrWhiteSpace(_apiKey) || _apiKey == "YOUR_TRACK_ASIA_API_KEY")
        {
            await ExternalAudit.FailureAsync(_audit, "TrackAsia", "DistanceMatrix", "NOT_CONFIGURED", 0, attempt: 0)
                .ConfigureAwait(false);
            _logger.LogWarning("TrackAsia API key is not configured for Distance Matrix ({Mode}, {Count} uncached points).",
                MapProfile(mode), missesByCacheKey.Count);

            var unavailable = RouteLegEstimate.Unavailable(ProviderName, nowUtc, "Chưa cấu hình khóa định tuyến TrackAsia.");
            foreach (var bucket in missesByCacheKey.Values)
            {
                foreach (var idx in bucket.TargetIndices)
                    results[idx] = unavailable;
            }
            return FinalizeResults(results, nowUtc);
        }

        // 3. Gọi TrackAsia Distance Matrix v1 với sources & destinations tường minh
        var missList = missesByCacheKey.ToList();
        var orderedPoints = new List<RoutePoint>(missList.Count + 1);
        int[] sourceIndices;
        int[] destinationIndices;

        if (oneToMany)
        {
            orderedPoints.Add(anchor);
            for (var k = 0; k < missList.Count; k++)
                orderedPoints.Add(missList[k].Value.Representative);

            sourceIndices = [0];
            destinationIndices = Enumerable.Range(1, missList.Count).ToArray();
        }
        else
        {
            for (var k = 0; k < missList.Count; k++)
                orderedPoints.Add(missList[k].Value.Representative);
            orderedPoints.Add(anchor);

            sourceIndices = Enumerable.Range(0, missList.Count).ToArray();
            destinationIndices = [missList.Count];
        }

        var url = BuildDistanceMatrixUrl(_baseUrl, mode, orderedPoints, sourceIndices, destinationIndices, _apiKey);
        var watch = Stopwatch.StartNew();

        try
        {
            using var httpResponse = await ExternalAudit.RunAsync(
                _audit,
                "TrackAsia",
                "DistanceMatrix",
                () => _httpClient.GetAsync(url, cancellationToken),
                cancellationToken).ConfigureAwait(false);

            if (!httpResponse.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "TrackAsia Distance Matrix returned HTTP {StatusCode} for profile {Mode} ({Count} elements).",
                    (int)httpResponse.StatusCode, MapProfile(mode), missList.Count);
                FillRemainingUnavailable(results, missList, nowUtc, "Dịch vụ tính thời gian di chuyển tạm thời phản hồi lỗi.");
                return FinalizeResults(results, nowUtc);
            }

            var payload = await httpResponse.Content
                .ReadFromJsonAsync<TrackAsiaMatrixResponse>(cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            if (payload is null)
            {
                await ExternalAudit.FailureAsync(_audit, "TrackAsia", "DistanceMatrix", "EMPTY_RESPONSE", watch.ElapsedMilliseconds)
                    .ConfigureAwait(false);
                FillRemainingUnavailable(results, missList, nowUtc, "Không đọc được phản hồi từ dịch vụ định tuyến.");
                return FinalizeResults(results, nowUtc);
            }

            if (string.Equals(payload.Code, "NoRoute", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(payload.Code, "NoTable", StringComparison.OrdinalIgnoreCase))
            {
                var noRoute = RouteLegEstimate.NoRoute(ProviderName, nowUtc);
                foreach (var entry in missList)
                {
                    if (entry.Value.Cacheable)
                        await TryWriteCacheAsync(entry.Key, CachedMatrixEntry.FromEstimate(noRoute), cancellationToken)
                            .ConfigureAwait(false);
                    foreach (var idx in entry.Value.TargetIndices)
                        results[idx] = noRoute;
                }
                return FinalizeResults(results, nowUtc);
            }

            if (!string.Equals(payload.Code, "Ok", StringComparison.OrdinalIgnoreCase) || payload.Durations is null)
            {
                await ExternalAudit.FailureAsync(
                    _audit, "TrackAsia", "DistanceMatrix", "INVALID_CODE", watch.ElapsedMilliseconds)
                    .ConfigureAwait(false);
                FillRemainingUnavailable(results, missList, nowUtc, "Dịch vụ định tuyến chưa trả về kết quả hợp lệ.");
                return FinalizeResults(results, nowUtc);
            }

            for (var k = 0; k < missList.Count; k++)
            {
                var (cacheKey, bucket) = (missList[k].Key, missList[k].Value);
                var row = oneToMany ? 0 : k;
                var col = oneToMany ? k : 0;

                double? durationSec = TryReadMatrixCell(payload.Durations, row, col);
                double? distanceM = TryReadMatrixCell(payload.Distances, row, col);

                // Kiểm tra độ lệch snap (ví dụ tọa độ giữa biển bị snap vài trăm km vào đất liền -> coi là NO_ROUTE)
                var srcSnap = TryReadSnapDistance(payload.Sources, row);
                var dstSnap = TryReadSnapDistance(payload.Destinations, col);
                var unreasonableSnap = (srcSnap.HasValue && srcSnap.Value > MaxReasonableSnapMeters)
                    || (dstSnap.HasValue && dstSnap.Value > MaxReasonableSnapMeters);

                RouteLegEstimate estimate;
                if (unreasonableSnap || !durationSec.HasValue || double.IsNaN(durationSec.Value) || durationSec.Value < 0)
                {
                    estimate = RouteLegEstimate.NoRoute(ProviderName, nowUtc);
                }
                else
                {
                    var roundedMeters = distanceM.HasValue && !double.IsNaN(distanceM.Value) && distanceM.Value >= 0
                        ? (int?)Math.Round(distanceM.Value, MidpointRounding.AwayFromZero)
                        : null;

                    var durationMin = durationSec.Value <= 0.0 && (roundedMeters is null or <= 15)
                        ? 0
                        : Math.Max(1, (int)Math.Ceiling(durationSec.Value / 60.0));

                    estimate = RouteLegEstimate.BaselineOk(
                        durationMin: durationMin,
                        distanceMeters: roundedMeters,
                        provider: ProviderName,
                        calculatedAtUtc: nowUtc,
                        fromCache: false);
                }

                if (bucket.Cacheable)
                    await TryWriteCacheAsync(cacheKey, CachedMatrixEntry.FromEstimate(estimate), cancellationToken)
                        .ConfigureAwait(false);

                foreach (var idx in bucket.TargetIndices)
                    results[idx] = estimate;
            }

            return FinalizeResults(results, nowUtc);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Tuyệt đối không log URL hoặc tọa độ cá nhân
            var isTimeout = ex is OperationCanceledException or TimeoutException;
            _logger.LogWarning(
                "TrackAsia Distance Matrix failed ({ErrorType}) for profile {Mode} ({Count} elements).",
                isTimeout ? "TIMEOUT" : ex.GetType().Name, MapProfile(mode), missList.Count);

            FillRemainingUnavailable(
                results,
                missList,
                nowUtc,
                isTimeout
                    ? "Hết thời gian chờ khi tính thời gian di chuyển."
                    : "Chưa tính được thời gian di chuyển do lỗi kết nối dịch vụ định tuyến.");
            return FinalizeResults(results, nowUtc);
        }
    }

    private static void FillRemainingUnavailable(
        RouteLegEstimate?[] results,
        List<KeyValuePair<string, (RoutePoint Representative, List<int> TargetIndices, bool Cacheable)>> missList,
        DateTime nowUtc,
        string reason)
    {
        var unavailable = RouteLegEstimate.Unavailable(ProviderName, nowUtc, reason);
        foreach (var entry in missList)
        {
            foreach (var idx in entry.Value.TargetIndices)
                results[idx] = unavailable;
        }
    }

    private static IReadOnlyList<RouteLegEstimate> FinalizeResults(RouteLegEstimate?[] results, DateTime nowUtc)
    {
        var output = new RouteLegEstimate[results.Length];
        for (var i = 0; i < results.Length; i++)
        {
            output[i] = results[i] ?? RouteLegEstimate.Unavailable(ProviderName, nowUtc);
        }
        return output;
    }

    private static bool IsValidCoordinate(RoutePoint p) =>
        double.IsFinite(p.Latitude) && double.IsFinite(p.Longitude)
        && p.Latitude is >= -90 and <= 90
        && p.Longitude is >= -180 and <= 180
        && !(Math.Abs(p.Latitude) < 0.0001 && Math.Abs(p.Longitude) < 0.0001);

    private static double? TryReadMatrixCell(double?[][]? matrix, int row, int col)
    {
        if (matrix is null || row < 0 || row >= matrix.Length)
            return null;
        var r = matrix[row];
        if (r is null || col < 0 || col >= r.Length)
            return null;
        return r[col];
    }

    private static double? TryReadSnapDistance(List<TrackAsiaMatrixWaypoint>? waypoints, int index)
    {
        if (waypoints is null || index < 0 || index >= waypoints.Count)
            return null;
        return waypoints[index]?.Distance;
    }

    private async Task<CachedMatrixEntry?> TryReadCacheAsync(string key, CancellationToken cancellationToken)
    {
        if (_cache is null) return null;
        try
        {
            return await _cache.GetAsync<CachedMatrixEntry>(key, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            return null;
        }
    }

    private async Task TryWriteCacheAsync(string key, CachedMatrixEntry entry, CancellationToken cancellationToken)
    {
        if (_cache is null) return;
        try
        {
            await _cache.SetAsync(key, entry, _cacheTtl, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Bỏ qua lỗi ghi cache để không ảnh hưởng luồng đánh giá hành trình
        }
    }

    private sealed class CachedMatrixEntry
    {
        public RouteLegStatus Status { get; set; }
        public int? DurationMin { get; set; }
        public int? DistanceMeters { get; set; }
        public string? QualityReason { get; set; }

        public static CachedMatrixEntry FromEstimate(RouteLegEstimate estimate) => new()
        {
            Status = estimate.Status,
            DurationMin = estimate.DurationMin,
            DistanceMeters = estimate.DistanceMeters,
            QualityReason = estimate.QualityReason
        };

        public RouteLegEstimate ToEstimate(DateTime nowUtc) =>
            Status == RouteLegStatus.Ok && DurationMin.HasValue
                ? RouteLegEstimate.BaselineOk(DurationMin.Value, DistanceMeters, ProviderName, nowUtc, fromCache: true)
                : RouteLegEstimate.NoRoute(ProviderName, nowUtc, QualityReason, fromCache: true);
    }

    private sealed class TrackAsiaMatrixResponse
    {
        [JsonPropertyName("code")] public string? Code { get; set; }
        [JsonPropertyName("durations")] public double?[][]? Durations { get; set; }
        [JsonPropertyName("distances")] public double?[][]? Distances { get; set; }
        [JsonPropertyName("sources")] public List<TrackAsiaMatrixWaypoint>? Sources { get; set; }
        [JsonPropertyName("destinations")] public List<TrackAsiaMatrixWaypoint>? Destinations { get; set; }
    }

    private sealed class TrackAsiaMatrixWaypoint
    {
        [JsonPropertyName("distance")] public double? Distance { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
    }
}
