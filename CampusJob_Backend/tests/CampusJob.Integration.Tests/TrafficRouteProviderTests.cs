using System.Net;
using System.Text;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Geo;
using CampusJob.Infrastructure.Integrations;
using CampusJob.Infrastructure.Integrations.TomTom;
using CampusJob.Infrastructure.Integrations.TrackAsia;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace CampusJob.Integration.Tests;

/// <summary>Toàn bộ dùng phản hồi giả: không gọi TomTom hay TrackAsia thật.</summary>
public sealed class TrafficRouteProviderTests
{
    private const string Key = "secret-test-key";
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);
    private static readonly RoutePoint Origin = new(21.036812, 105.782544, IsPrivate: true);
    private static readonly RoutePoint Destination = new(20.971234, 105.778765);

    [Fact]
    public async Task Pacer_SpreadsCallsMadeAtTheSameTime()
    {
        var pacer = new TomTomPacer(Options.Create(new TomTomSettings { RequestsPerSecond = 20 }));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        await Task.WhenAll(pacer.WaitAsync(), pacer.WaitAsync(), pacer.WaitAsync(), pacer.WaitAsync());

        Assert.True(watch.ElapsedMilliseconds >= 120, $"{watch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public async Task TomTom_ReadsThreeRoutesWithStepsAndPolyline()
    {
        var handler = new FakeHandler(_ => Json(TomTomBody(3)));
        var result = await TomTom(handler).GetRoutesAsync(Depart());

        Assert.Equal(TrafficRouteStatus.Ok, result.Status);
        Assert.Equal(RouteEstimateBasis.Forecast, result.Basis);
        Assert.Equal(3, result.Routes.Count);
        var route = result.Routes[0];
        Assert.Equal(36, route.DurationMin);
        Assert.Equal(23, route.FreeFlowMin);
        Assert.Equal(9900, route.DistanceMeters);
        Assert.Equal(2, PolylineCodec.Decode(route.Polyline).Count);
        Assert.Equal(["Xuất phát trên Xuân Thủy", "Rẽ trái"], route.Steps.Select(x => x.Text));
        Assert.Equal([120, 0], route.Steps.Select(x => x.DistanceMeters));

        var url = Assert.Single(handler.Requests);
        Assert.Contains("/routing/1/calculateRoute/21.036812,105.782544:20.971234,105.778765/json", url);
        Assert.Contains("travelMode=motorcycle", url);
        Assert.Contains("maxAlternatives=2", url);
        Assert.Contains("instructionsType=coded", url);
    }

    [Fact]
    public async Task TomTom_SendsDepartureInVietnamTime()
    {
        var handler = new FakeHandler(_ => Json(TomTomBody(1)));
        await TomTom(handler).GetRoutesAsync(new TrafficRouteRequest(
            Origin, Destination, RouteTravelMode.Walk,
            DepartAt: new DateTimeOffset(2026, 12, 29, 10, 30, 0, TimeSpan.Zero)));

        var url = Assert.Single(handler.Requests);
        Assert.Contains("departAt=2026-12-29T17%3A30%3A00%2B07%3A00", url);
        Assert.Contains("travelMode=pedestrian", url);
        Assert.DoesNotContain("arriveAt", url);
    }

    [Fact]
    public async Task TomTom_SendsArriveByWithoutSteps()
    {
        var handler = new FakeHandler(_ => Json(TomTomBody(1)));
        var result = await TomTom(handler).GetRoutesAsync(new TrafficRouteRequest(
            Origin, Destination, RouteTravelMode.Moto,
            ArriveAt: new DateTimeOffset(2026, 12, 29, 17, 50, 0, Vietnam), MaxRoutes: 1, IncludeSteps: false));

        var url = Assert.Single(handler.Requests);
        Assert.Contains("arriveAt=", url);
        Assert.DoesNotContain("departAt", url);
        Assert.DoesNotContain("instructionsType", url);
        Assert.Contains("maxAlternatives=0", url);
        Assert.Empty(result.Routes[0].Steps);
        Assert.NotNull(result.Routes[0].DepartAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("your-tomtom-api-key")]
    public async Task TomTom_WithoutKeyMakesNoCall(string apiKey)
    {
        var handler = new FakeHandler(_ => Json(TomTomBody(1)));
        var budget = new FakeBudget();
        var result = await TomTom(handler, budget, apiKey).GetRoutesAsync(Depart());

        Assert.Equal(TrafficFallbackReason.NotConfigured, result.FallbackReason);
        Assert.Empty(handler.Requests);
        Assert.Equal(0, budget.Consumed);
    }

    [Theory]
    [InlineData(TomTomBudgetResult.LimitReached, TrafficFallbackReason.DailyLimitReached)]
    [InlineData(TomTomBudgetResult.Unavailable, TrafficFallbackReason.ProviderError)]
    public async Task TomTom_BudgetBlocksTheCall(TomTomBudgetResult budget, TrafficFallbackReason reason)
    {
        var handler = new FakeHandler(_ => Json(TomTomBody(1)));
        var result = await TomTom(handler, new FakeBudget(budget)).GetRoutesAsync(Depart());

        Assert.Equal(TrafficRouteStatus.Unavailable, result.Status);
        Assert.Equal(reason, result.FallbackReason);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task TomTom_DoesNotRetryRejectedKey()
    {
        var handler = new FakeHandler(_ => Json("{}", HttpStatusCode.Forbidden));
        var result = await TomTom(handler).GetRoutesAsync(Depart());

        Assert.Equal(TrafficFallbackReason.ProviderError, result.FallbackReason);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task TomTom_RetriesOnceAfterTooManyRequestsAndCountsBothCalls()
    {
        var calls = 0;
        var handler = new FakeHandler(_ => ++calls == 1
            ? Json("{}", HttpStatusCode.TooManyRequests)
            : Json(TomTomBody(1)));
        var budget = new FakeBudget();
        var result = await TomTom(handler, budget).GetRoutesAsync(Depart());

        Assert.Equal(TrafficRouteStatus.Ok, result.Status);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(2, budget.Consumed);
    }

    [Fact]
    public async Task TomTom_GivesUpAfterSecondServerError()
    {
        var handler = new FakeHandler(_ => Json("{}", HttpStatusCode.ServiceUnavailable));
        var result = await TomTom(handler).GetRoutesAsync(Depart());

        Assert.Equal(TrafficFallbackReason.ProviderError, result.FallbackReason);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Theory]
    [InlineData("MAP_MATCHING_FAILURE")]
    [InlineData("NO_ROUTE_FOUND")]
    public async Task TomTom_UnmatchablePointIsNoRoute(string code)
    {
        var handler = new FakeHandler(_ => Json(
            "{\"detailedError\":{\"code\":\"" + code + "\"}}", HttpStatusCode.BadRequest));
        var result = await TomTom(handler).GetRoutesAsync(Depart());

        Assert.Equal(TrafficRouteStatus.NoRoute, result.Status);
        Assert.Equal(RouteEstimateBasis.Forecast, result.Basis);
        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"routes":[]}""")]
    public async Task TomTom_UnreadableResponseIsProviderError(string body)
    {
        var result = await TomTom(new FakeHandler(_ => Json(body))).GetRoutesAsync(Depart());

        Assert.Equal(TrafficRouteStatus.Unavailable, result.Status);
        Assert.Equal(TrafficFallbackReason.ProviderError, result.FallbackReason);
    }

    [Fact]
    public async Task TomTom_CallerCancellationIsNotSwallowed()
    {
        using var source = new CancellationTokenSource();
        var handler = new FakeHandler(_ =>
        {
            source.Cancel();
            throw new OperationCanceledException(source.Token);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => TomTom(handler).GetRoutesAsync(Depart(), source.Token));
    }

    [Fact]
    public async Task Providers_NeverLogKeyOrCoordinates()
    {
        var logger = new CaptureLogger();
        foreach (var status in new[] { HttpStatusCode.Forbidden, HttpStatusCode.BadRequest, HttpStatusCode.InternalServerError })
        {
            await TomTom(new FakeHandler(_ => Json("{}", status)), logger: logger).GetRoutesAsync(Depart());
            await Directions(new FakeHandler(_ => Json("{}", status)), logger: logger).GetRoutesAsync(Depart());
        }
        await TomTom(new FakeHandler(_ => throw new HttpRequestException("lỗi mạng")), logger: logger).GetRoutesAsync(Depart());

        Assert.NotEmpty(logger.Messages);
        Assert.All(logger.Messages, message =>
        {
            Assert.DoesNotContain(Key, message);
            Assert.DoesNotContain("21.036", message);
            Assert.DoesNotContain("105.782", message);
        });
    }

    [Theory]
    [InlineData("DEPART", "Xuân Thủy", "Xuất phát trên Xuân Thủy")]
    [InlineData("DEPART", null, "Xuất phát")]
    [InlineData("TURN_LEFT", "Hồ Tùng Mậu", "Rẽ trái vào Hồ Tùng Mậu")]
    [InlineData("TURN_RIGHT", "", "Rẽ phải")]
    [InlineData("SHARP_LEFT", null, "Rẽ ngoặt trái")]
    [InlineData("SHARP_RIGHT", "A", "Rẽ ngoặt phải vào A")]
    [InlineData("BEAR_LEFT", "A", "Chếch trái vào A")]
    [InlineData("BEAR_RIGHT", null, "Chếch phải")]
    [InlineData("KEEP_LEFT", null, "Đi bên trái")]
    [InlineData("KEEP_RIGHT", "A", "Đi bên phải vào A")]
    [InlineData("STRAIGHT", "A", "Đi thẳng theo A")]
    [InlineData("FOLLOW", null, "Đi thẳng")]
    [InlineData("MAKE_UTURN", null, "Quay đầu")]
    [InlineData("ROUNDABOUT_LEFT", "A", "Qua vòng xuyến, ra A")]
    [InlineData("ROUNDABOUT_CROSS", null, "Đi qua vòng xuyến")]
    [InlineData("TAKE_EXIT", null, "Ra lối kế tiếp")]
    [InlineData("ARRIVE_LEFT", "A", "Đến nơi, điểm đến bên trái")]
    [InlineData("ARRIVE_RIGHT", null, "Đến nơi, điểm đến bên phải")]
    [InlineData("ARRIVE", "A", "Đã đến nơi")]
    [InlineData("SOMETHING_NEW", "A", "Đi tiếp vào A")]
    [InlineData(null, null, "Đi tiếp")]
    public void Instructions_AreBuiltInVietnamese(string? maneuver, string? street, string expected) =>
        Assert.Equal(expected, TomTomInstructionFormatter.Format(maneuver, street));

    [Fact]
    public async Task Directions_ReadsOneBaselineRouteAndStripsHtml()
    {
        var handler = new FakeHandler(_ => Json(DirectionsBody(Destination)));
        var result = await Directions(handler).GetRoutesAsync(Depart());

        Assert.Equal(TrafficRouteStatus.Ok, result.Status);
        Assert.Equal(RouteEstimateBasis.Baseline, result.Basis);
        var route = Assert.Single(result.Routes);
        Assert.Equal(9500, route.DistanceMeters);
        Assert.Equal(25, route.DurationMin);
        Assert.Null(route.FreeFlowMin);
        Assert.Equal("Rẽ phải vào Lê Đức Thọ & đi thẳng", Assert.Single(route.Steps).Text);
        var url = Assert.Single(handler.Requests);
        Assert.Contains("/route/v2/directions/json?origin=21.036812,105.782544&destination=20.971234,105.778765&mode=motorcycling", url);
    }

    [Fact]
    public async Task Directions_ZeroResultsIsNoRoute()
    {
        var result = await Directions(new FakeHandler(_ => Json("""{"status":"ZERO_RESULTS","routes":[]}""")))
            .GetRoutesAsync(Depart());

        Assert.Equal(TrafficRouteStatus.NoRoute, result.Status);
    }

    [Fact]
    public async Task Directions_EndPointFarFromRequestIsNoRoute()
    {
        var result = await Directions(new FakeHandler(_ => Json(DirectionsBody(new RoutePoint(16.05, 108.2)))))
            .GetRoutesAsync(Depart());

        Assert.Equal(TrafficRouteStatus.NoRoute, result.Status);
    }

    [Fact]
    public async Task Fallback_KeepsForecastWithoutCallingTheSecondProvider()
    {
        var secondary = new FakeHandler(_ => Json(DirectionsBody(Destination)));
        var provider = new FallbackTrafficRouteProvider(TomTom(new FakeHandler(_ => Json(TomTomBody(1)))), Directions(secondary));

        var result = await provider.GetRoutesAsync(Depart());

        Assert.Equal(RouteEstimateBasis.Forecast, result.Basis);
        Assert.Empty(secondary.Requests);
    }

    [Fact]
    public async Task Fallback_NoRouteIsNotRetriedElsewhere()
    {
        var secondary = new FakeHandler(_ => Json(DirectionsBody(Destination)));
        var primary = TomTom(new FakeHandler(_ => Json(
            """{"detailedError":{"code":"NO_ROUTE_FOUND"}}""", HttpStatusCode.BadRequest)));

        var result = await new FallbackTrafficRouteProvider(primary, Directions(secondary)).GetRoutesAsync(Depart());

        Assert.Equal(TrafficRouteStatus.NoRoute, result.Status);
        Assert.Empty(secondary.Requests);
    }

    [Theory]
    [InlineData(TomTomBudgetResult.LimitReached, Key, TrafficFallbackReason.DailyLimitReached)]
    [InlineData(TomTomBudgetResult.Unavailable, Key, TrafficFallbackReason.ProviderError)]
    [InlineData(TomTomBudgetResult.Allowed, "", TrafficFallbackReason.NotConfigured)]
    public async Task Fallback_UsesDirectionsAndKeepsTheReason(
        TomTomBudgetResult budget, string apiKey, TrafficFallbackReason reason)
    {
        var primary = TomTom(new FakeHandler(_ => Json(TomTomBody(1))), new FakeBudget(budget), apiKey);
        var secondary = Directions(new FakeHandler(_ => Json(DirectionsBody(Destination))));

        var result = await new FallbackTrafficRouteProvider(primary, secondary).GetRoutesAsync(Depart());

        Assert.Equal(TrafficRouteStatus.Ok, result.Status);
        Assert.Equal(RouteEstimateBasis.Baseline, result.Basis);
        Assert.Equal(reason, result.FallbackReason);
    }

    [Fact]
    public async Task Fallback_BothFailingIsUnavailable()
    {
        var provider = new FallbackTrafficRouteProvider(
            TomTom(new FakeHandler(_ => Json("{}", HttpStatusCode.Forbidden))),
            Directions(new FakeHandler(_ => Json("{}", HttpStatusCode.InternalServerError))));

        var result = await provider.GetRoutesAsync(Depart());

        Assert.Equal(TrafficRouteStatus.Unavailable, result.Status);
        Assert.Equal(TrafficFallbackReason.ProviderError, result.FallbackReason);
    }

    [Fact]
    public async Task Fallback_ArriveByNeverUsesDirections()
    {
        var secondary = new FakeHandler(_ => Json(DirectionsBody(Destination)));
        var provider = new FallbackTrafficRouteProvider(
            TomTom(new FakeHandler(_ => Json("{}", HttpStatusCode.Forbidden))), Directions(secondary));

        var result = await provider.GetRoutesAsync(new TrafficRouteRequest(
            Origin, Destination, RouteTravelMode.Moto,
            ArriveAt: new DateTimeOffset(2026, 12, 29, 17, 50, 0, Vietnam)));

        Assert.Equal(TrafficRouteStatus.Unavailable, result.Status);
        Assert.Empty(secondary.Requests);
    }

    private static TrafficRouteRequest Depart() => new(
        Origin, Destination, RouteTravelMode.Moto,
        DepartAt: new DateTimeOffset(2026, 12, 29, 17, 30, 0, Vietnam));

    private static TomTomRouteProvider TomTom(
        FakeHandler handler,
        FakeBudget? budget = null,
        string apiKey = Key,
        CaptureLogger? logger = null) =>
        new(new HttpClient(handler),
            Options.Create(new TomTomSettings { ApiKey = apiKey }),
            budget ?? new FakeBudget(),
            logger?.For<TomTomRouteProvider>() ?? new CaptureLogger().For<TomTomRouteProvider>());

    private static TrackAsiaDirectionsProvider Directions(FakeHandler handler, CaptureLogger? logger = null) =>
        new(new HttpClient(handler),
            Options.Create(new TrackAsiaSettings { ApiKey = Key }),
            logger?.For<TrackAsiaDirectionsProvider>() ?? new CaptureLogger().For<TrackAsiaDirectionsProvider>());

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static string TomTomBody(int routes)
    {
        const string route = """
            {"summary":{"lengthInMeters":9900,"travelTimeInSeconds":2106,"noTrafficTravelTimeInSeconds":1363,
              "departureTime":"2026-12-29T17:14:58+07:00"},
             "legs":[{"points":[{"latitude":21.036812,"longitude":105.782544},{"latitude":20.971234,"longitude":105.778765}]}],
             "guidance":{"instructions":[
               {"routeOffsetInMeters":0,"maneuver":"DEPART","street":"Xuân Thủy"},
               {"routeOffsetInMeters":120,"maneuver":"TURN_LEFT"}]}}
            """;
        return "{\"routes\":[" + string.Join(',', Enumerable.Repeat(route, routes)) + "]}";
    }

    private static string DirectionsBody(RoutePoint end)
    {
        var polyline = PolylineCodec.Encode([(Origin.Latitude, Origin.Longitude), (end.Latitude, end.Longitude)])
            .Replace("\\", "\\\\", StringComparison.Ordinal);
        var body = """
            {"status":"OK","routes":[{"overview_polyline":{"points":"__POLYLINE__"},
              "legs":[{"distance":{"value":9500},"duration":{"value":1441},
                "steps":[{"html_instructions":"Rẽ phải vào <b>Lê Đức Thọ</b> &amp; đi thẳng","distance":{"value":9500}}]}]}]}
            """;
        return body.Replace("__POLYLINE__", polyline, StringComparison.Ordinal);
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!.AbsoluteUri);
            return Task.FromResult(respond(request));
        }
    }

    private sealed class FakeBudget(TomTomBudgetResult result = TomTomBudgetResult.Allowed) : ITomTomDailyBudget
    {
        public int Consumed { get; private set; }

        public Task<TomTomBudgetResult> TryConsumeAsync(CancellationToken cancellationToken)
        {
            Consumed++;
            return Task.FromResult(result);
        }
    }

    private sealed class CaptureLogger
    {
        public List<string> Messages { get; } = [];

        public ILogger<T> For<T>() => new Typed<T>(this);

        private sealed class Typed<T>(CaptureLogger owner) : ILogger<T>
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) =>
                owner.Messages.Add(formatter(state, exception) + exception);
        }
    }
}
