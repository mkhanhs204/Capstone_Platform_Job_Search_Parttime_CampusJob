using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Geo;
using CampusJob.Infrastructure.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Integrations.TomTom;

/// <summary>
/// Gọi TomTom Routing v1 để lấy tuyến đường và thời gian dự báo theo giờ.
/// URL chứa khóa API và tọa độ cá nhân nên không bao giờ được ghi log.
/// </summary>
public sealed class TomTomRouteProvider : ITrafficRouteProvider
{
    public const string ProviderName = "TomTom";

    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly TomTomSettings _settings;
    private readonly ITomTomDailyBudget _budget;
    private readonly ILogger<TomTomRouteProvider> _logger;
    private readonly ISystemAudit? _audit;
    private readonly TomTomPacer? _pacer;

    public TomTomRouteProvider(
        HttpClient httpClient,
        IOptions<TomTomSettings> settings,
        ITomTomDailyBudget budget,
        ILogger<TomTomRouteProvider> logger,
        ISystemAudit? audit = null,
        TomTomPacer? pacer = null)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _budget = budget;
        _logger = logger;
        _audit = audit;
        _pacer = pacer;
    }

    public async Task<TrafficRouteResult> GetRoutesAsync(
        TrafficRouteRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.EnsureValid();

        if (!_settings.IsConfigured)
            return Failed(TrafficFallbackReason.NotConfigured);

        var url = BuildUrl(request);
        var watch = Stopwatch.StartNew();
        var totalBudget = TimeSpan.FromSeconds(Math.Max(1, _settings.TotalBudgetSeconds));

        for (var attempt = 1; ; attempt++)
        {
            var consumed = await _budget.TryConsumeAsync(cancellationToken).ConfigureAwait(false);
            if (consumed == TomTomBudgetResult.LimitReached)
                return Failed(TrafficFallbackReason.DailyLimitReached);
            if (consumed == TomTomBudgetResult.Unavailable)
                return Failed(TrafficFallbackReason.ProviderError);

            // Thời gian xếp hàng không tính vào ngân sách chờ TomTom trả lời.
            if (_pacer is not null)
            {
                watch.Stop();
                await _pacer.WaitAsync(cancellationToken).ConfigureAwait(false);
                watch.Start();
            }

            var remaining = totalBudget - watch.Elapsed;
            var perCall = TimeSpan.FromSeconds(Math.Max(1, _settings.TimeoutSeconds));
            var (result, retryable) = await SendOnceAsync(
                    url, request, remaining < perCall ? remaining : perCall, attempt, cancellationToken)
                .ConfigureAwait(false);

            if (!retryable || attempt >= 2 || watch.Elapsed + RetryDelay >= totalBudget)
                return result;

            _logger.LogInformation("Thử lại TomTom sau lỗi tạm thời.");
            await Task.Delay(RetryDelay, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<(TrafficRouteResult Result, bool Retryable)> SendOnceAsync(
        string url,
        TrafficRouteRequest request,
        TimeSpan timeout,
        int attempt,
        CancellationToken cancellationToken)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout > TimeSpan.Zero ? timeout : TimeSpan.FromMilliseconds(1));

        try
        {
            using var response = await ExternalAudit.RunAsync(
                _audit,
                ProviderName,
                "CalculateRoute",
                () => _httpClient.GetAsync(url, timeoutSource.Token),
                cancellationToken,
                attempt).ConfigureAwait(false);

            var body = await response.Content.ReadAsStringAsync(timeoutSource.Token).ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
                return (ReadRoutes(body, request), false);

            var status = response.StatusCode;
            if (status == HttpStatusCode.BadRequest)
            {
                var code = ReadErrorCode(body);
                if (code is "MAP_MATCHING_FAILURE" or "NO_ROUTE_FOUND")
                    return (TrafficRouteResult.NoRoute(RouteEstimateBasis.Forecast, ProviderName), false);

                _logger.LogWarning("TomTom từ chối yêu cầu (HTTP 400, mã {ErrorCode}).", code ?? "không rõ");
                return (Failed(TrafficFallbackReason.ProviderError), false);
            }

            if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                _logger.LogError("TomTom từ chối khóa (HTTP {StatusCode}), kiểm tra cấu hình.", (int)status);
                return (Failed(TrafficFallbackReason.ProviderError), false);
            }

            _logger.LogWarning("TomTom trả về HTTP {StatusCode}.", (int)status);
            var transient = status == HttpStatusCode.TooManyRequests || (int)status >= 500;
            return (Failed(TrafficFallbackReason.ProviderError), transient);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or TimeoutException or IOException)
        {
            _logger.LogWarning("Không gọi được TomTom ({ErrorType}).", ex.GetType().Name);
            return (Failed(TrafficFallbackReason.ProviderError), true);
        }
    }

    private string BuildUrl(TrafficRouteRequest request)
    {
        var baseUrl = (string.IsNullOrWhiteSpace(_settings.BaseUrl) ? "https://api.tomtom.com" : _settings.BaseUrl).TrimEnd('/');
        var travelMode = request.Mode == RouteTravelMode.Walk ? "pedestrian" : "motorcycle";
        var timeName = request.DepartAt.HasValue ? "departAt" : "arriveAt";
        var time = (request.DepartAt ?? request.ArriveAt)!.Value
            .ToOffset(VietnamOffset)
            .ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
        var alternatives = Math.Clamp(request.MaxRoutes - 1, 0, 5);

        var url = string.Create(
            CultureInfo.InvariantCulture,
            $"{baseUrl}/routing/1/calculateRoute/{request.Origin.Latitude:F6},{request.Origin.Longitude:F6}:{request.Destination.Latitude:F6},{request.Destination.Longitude:F6}/json?key={Uri.EscapeDataString(_settings.ApiKey)}&traffic=true&computeTravelTimeFor=all&travelMode={travelMode}&maxAlternatives={alternatives}&{timeName}={Uri.EscapeDataString(time)}");

        return request.IncludeSteps ? url + "&instructionsType=coded" : url;
    }

    private TrafficRouteResult ReadRoutes(string body, TrafficRouteRequest request)
    {
        TomTomResponse? payload;
        try
        {
            payload = JsonSerializer.Deserialize<TomTomResponse>(body, JsonOptions);
        }
        catch (JsonException)
        {
            _logger.LogWarning("Không đọc được phản hồi của TomTom.");
            return Failed(TrafficFallbackReason.ProviderError);
        }

        var routes = new List<TrafficRoute>();
        foreach (var route in payload?.Routes ?? [])
        {
            if (route.Summary is not { } summary)
                continue;

            var points = (route.Legs ?? [])
                .SelectMany(leg => leg.Points ?? [])
                .Select(point => (point.Latitude, point.Longitude))
                .ToArray();
            if (points.Length < 2)
                continue;

            routes.Add(new TrafficRoute(
                DistanceMeters: summary.LengthInMeters,
                DurationMin: ToMinutes(summary.TravelTimeInSeconds),
                FreeFlowMin: summary.NoTrafficTravelTimeInSeconds is { } freeFlow ? ToMinutes(freeFlow) : null,
                DepartAt: summary.DepartureTime,
                Polyline: PolylineCodec.Encode(points),
                Steps: request.IncludeSteps ? ReadSteps(route.Guidance) : []));
        }

        if (routes.Count == 0)
        {
            _logger.LogWarning("Phản hồi của TomTom không có tuyến dùng được.");
            return Failed(TrafficFallbackReason.ProviderError);
        }

        return new TrafficRouteResult(
            TrafficRouteStatus.Ok,
            RouteEstimateBasis.Forecast,
            routes.Take(Math.Max(1, request.MaxRoutes)).ToArray(),
            TrafficFallbackReason.None,
            ProviderName);
    }

    private static IReadOnlyList<TrafficRouteStep> ReadSteps(TomTomGuidance? guidance)
    {
        var instructions = guidance?.Instructions ?? [];
        var steps = new TrafficRouteStep[instructions.Count];

        for (var i = 0; i < instructions.Count; i++)
        {
            var current = instructions[i];
            var distance = i + 1 < instructions.Count
                ? Math.Max(0, instructions[i + 1].RouteOffsetInMeters - current.RouteOffsetInMeters)
                : 0;
            steps[i] = new TrafficRouteStep(
                TomTomInstructionFormatter.Format(current.Maneuver, current.Street),
                distance);
        }

        return steps;
    }

    private static string? ReadErrorCode(string body)
    {
        try
        {
            return JsonSerializer.Deserialize<TomTomErrorResponse>(body, JsonOptions)?.DetailedError?.Code;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static int ToMinutes(int seconds) => Math.Max(1, (int)Math.Ceiling(seconds / 60.0));

    private static TrafficRouteResult Failed(TrafficFallbackReason reason) =>
        TrafficRouteResult.Unavailable(reason, ProviderName);

    private sealed record TomTomResponse(List<TomTomRoute>? Routes);

    private sealed record TomTomRoute(TomTomSummary? Summary, List<TomTomLeg>? Legs, TomTomGuidance? Guidance);

    private sealed record TomTomSummary(
        int LengthInMeters,
        int TravelTimeInSeconds,
        int? NoTrafficTravelTimeInSeconds,
        DateTimeOffset? DepartureTime);

    private sealed record TomTomLeg(List<TomTomPoint>? Points);

    private sealed record TomTomPoint(double Latitude, double Longitude);

    private sealed record TomTomGuidance(List<TomTomInstruction>? Instructions);

    private sealed record TomTomInstruction(int RouteOffsetInMeters, string? Maneuver, string? Street);

    private sealed record TomTomErrorResponse(
        [property: JsonPropertyName("detailedError")] TomTomDetailedError? DetailedError);

    private sealed record TomTomDetailedError(string? Code);
}
