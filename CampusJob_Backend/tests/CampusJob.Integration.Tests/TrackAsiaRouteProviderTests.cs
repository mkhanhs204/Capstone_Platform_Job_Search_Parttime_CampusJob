using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CampusJob.API.Controllers;
using CampusJob.API.Middleware;
using CampusJob.Application.Abstractions.Caching;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Journeys.DTOs;
using CampusJob.Application.Features.Journeys.Queries.EvaluateJourney;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Integrations.TrackAsia;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;
using Xunit;

namespace CampusJob.Integration.Tests;

public sealed class TrackAsiaRouteProviderTests
{
    private static readonly DateTime FixedUtc = new(2026, 11, 24, 10, 0, 0, DateTimeKind.Utc);
    private static readonly RoutePoint VnuOrigin = new(21.0381, 105.7826);
    private static readonly RoutePoint XuanThuyDest = new(21.0368, 105.7832);
    private static readonly RoutePoint ChuaBocDest = new(21.0091, 105.8286);

    [Fact]
    public async Task Milestone4_PostOnlyRoutesBothLegsWithoutPersistingPrivateCoordinates()
    {
        var cache = new InMemoryTestCache();
        var audit = new CaptureAudit();
        var matrices = new List<Uri>();
        var provider = CreateProvider(new FakeHttpMessageHandler(req =>
        {
            var uri = req.RequestUri!;
            matrices.Add(uri);
            if (uri.Query.Contains("destinations=1;", StringComparison.Ordinal))
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"code":"Ok","durations":[[900,1800]],"distances":[[2500,6000]]}""",
                        Encoding.UTF8, "application/json")
                };
            throw new HttpRequestException("TrackAsia upstream network error.");
        }), "test-key-private", cache, audit);

        var friday = new DateOnly(2026, 11, 27);
        var job = new Job
        {
            Id = 41, Title = "Ca Web", Address = "Cầu Giấy",
            Location = new Point(XuanThuyDest.Longitude, XuanThuyDest.Latitude) { SRID = 4326 },
            LocationSource = JobLocationSource.RecruiterConfirmedPin, JobType = JobType.SpecificShift,
            Status = JobStatus.Open, AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired, ExpiredAtUtc = FixedUtc.AddDays(6),
        };
        job.JobTimeSlots = [new JobTimeSlot { Id = 70, Job = job, JobId = job.Id, WorkDate = friday, StartTime = new(20, 0, 0), EndTime = new(0, 30, 0), Vacancies = 1 }];

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(JourneysController).Assembly);
        builder.Services.AddRateLimiter(options => options.AddFixedWindowLimiter("JourneyEvaluate", limiter =>
        {
            limiter.PermitLimit = 10;
            limiter.Window = TimeSpan.FromMinutes(1);
        }));
        builder.Services.AddSingleton<ISystemAudit>(audit);
        builder.Services.AddSingleton(new EvaluateJourneyHandler(new JourneyJobs(job), provider, new FixedClock(FixedUtc)));
        await using var app = builder.Build();
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseMiddleware<RequestLoggingMiddleware>();
        app.UseMiddleware<AuditContextMiddleware>();
        app.UseRateLimiter();
        app.MapControllers();
        await app.StartAsync();

        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        const string route = "/api/journeys/evaluate";
        var request = new EvaluateJourneyRequest([new(job.Id)], new(21.047135, 105.791357), friday, new(19, 15, 0),
            AfterShift: new("school-to-home", new(21.017293, 105.832579), "2026-11-28T01:00"));

        using var get = await client.GetAsync(route);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, get.StatusCode);
        using var invalid = await client.PostAsJsonAsync(route, request with { AfterShift = request.AfterShift! with { MustArriveByAt = "01:00" } });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Empty(matrices);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var response = await client.PostAsJsonAsync(route, request);
            response.EnsureSuccessStatusCode();
            Assert.Equal(route, response.RequestMessage!.RequestUri!.PathAndQuery);
            var json = await response.Content.ReadAsStringAsync();
            Assert.Contains("2026-11-28T00:30", json);
            Assert.Contains("ROUTE_UNAVAILABLE", json);
            Assert.Contains("\"meetsRequiredConstraints\":null", json);
            Assert.DoesNotContain("105.791357", json);
            Assert.DoesNotContain("105.832579", json);
        }
        Assert.Equal(4, matrices.Count);
        Assert.Contains("sources=0&destinations=1;2", matrices[0].Query);
        Assert.Contains("sources=0&destinations=1&", matrices[1].Query);
        Assert.All(matrices, uri => Assert.DoesNotContain("fallback_speed", uri.Query));
        Assert.Equal(0, cache.Count);
        Assert.Equal(2, audit.Logs.Count);
        var logs = JsonSerializer.Serialize(audit.Logs);
        Assert.Contains(route, logs);
        foreach (var sensitive in new[] { "105.791357", "105.832579", "test-key-private", "/distance-matrix/" })
            Assert.DoesNotContain(sensitive, logs);
    }

    [Fact]
    public async Task TrackAsiaRouteProvider_SendsExactSourcesDestinationsWithoutFallbackSpeed_AndCachesBy165mGrid()
    {
        var capturedUris = new List<Uri>();
        var handler = new FakeHttpMessageHandler(req =>
        {
            capturedUris.Add(req.RequestUri!);
            const string json = """
                {
                  "code": "Ok",
                  "durations": [[149.3, 885.7]],
                  "distances": [[740.3, 7162.8]],
                  "sources": [{"distance": 5.6}],
                  "destinations": [{"distance": 10.4}, {"distance": 11.7}]
                }
                """;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });

        var cache = new InMemoryTestCache();
        var provider = CreateProvider(handler, apiKey: "test-key-123", cache: cache);

        // Lượt gọi 1: 1 origin -> 2 destinations (moto)
        var first = await provider.EstimateOneToManyAsync(
            VnuOrigin,
            [XuanThuyDest, ChuaBocDest],
            RouteTravelMode.Moto,
            new DateTimeOffset(FixedUtc, TimeSpan.Zero));

        Assert.Single(capturedUris);
        var uri = capturedUris[0];
        Assert.StartsWith("/distance-matrix/v1/moto/", uri.AbsolutePath);
        // Thứ tự OSRM chuẩn: lng,lat
        Assert.Contains("105.7826,21.0381;105.7832,21.0368;105.8286,21.0091", uri.AbsolutePath);
        Assert.Contains("sources=0&destinations=1;2", uri.Query);
        Assert.Contains("annotations=duration,distance", uri.Query);
        Assert.DoesNotContain("fallback_speed", uri.Query, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(2, first.Count);
        Assert.Equal(RouteLegStatus.Ok, first[0].Status);
        Assert.Equal(3, first[0].DurationMin); // ceil(149.3 / 60) = 3 phút
        Assert.Equal(3, first[0].DurationLowMin);
        Assert.Equal(3, first[0].DurationHighMin);
        Assert.Equal(740, first[0].DistanceMeters);
        Assert.False(first[0].FromCache);

        Assert.Equal(RouteLegStatus.Ok, first[1].Status);
        Assert.Equal(15, first[1].DurationMin); // ceil(885.7 / 60) = 15 phút
        Assert.Equal(7163, first[1].DistanceMeters);
        Assert.False(first[1].FromCache);

        // Lượt gọi 2: dịch tọa độ ~25m trong cùng ô lưới ~165m -> phải trúng cache 100%, KHÔNG gọi thêm HTTP!
        var slightlyMovedOrigin = new RoutePoint(21.0382, 105.7827);
        var second = await provider.EstimateOneToManyAsync(
            slightlyMovedOrigin,
            [XuanThuyDest, ChuaBocDest],
            RouteTravelMode.Moto,
            new DateTimeOffset(FixedUtc, TimeSpan.Zero));

        Assert.Single(capturedUris);
        Assert.All(second, leg => Assert.True(leg.FromCache));
        Assert.Equal(3, second[0].DurationMin);
        Assert.Equal(15, second[1].DurationMin);
    }

    [Fact]
    public async Task TrackAsiaRouteProvider_ManyToOne_UsesExplicitReturnSourcesAndDestinationIndex()
    {
        Uri? captured = null;
        var handler = new FakeHttpMessageHandler(req =>
        {
            captured = req.RequestUri;
            const string json = """
                {
                  "code": "Ok",
                  "durations": [[240.0], [900.0]],
                  "distances": [[320.0], [6980.5]]
                }
                """;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });

        var provider = CreateProvider(handler, apiKey: "test-key-123");
        var res = await provider.EstimateManyToOneAsync(
            [XuanThuyDest, ChuaBocDest],
            VnuOrigin,
            RouteTravelMode.Walk,
            new DateTimeOffset(FixedUtc, TimeSpan.Zero));

        Assert.NotNull(captured);
        Assert.StartsWith("/distance-matrix/v1/walk/", captured!.AbsolutePath);
        Assert.Contains("sources=0;1&destinations=2", captured.Query);
        Assert.DoesNotContain("fallback_speed", captured.Query, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(4, res[0].DurationMin);
        Assert.Equal(15, res[1].DurationMin);
    }

    [Fact]
    public async Task TrackAsiaRouteProvider_NullCellReturnsNoRoute_AndTimeoutOrMissingKeyReturnsRouteUnavailableWithAudit()
    {
        // 1. Phần tử null -> NO_ROUTE (không bao giờ chia Haversine)
        var nullHandler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"code":"Ok","durations":[[null]],"distances":[[null]]}""",
                    Encoding.UTF8,
                    "application/json")
            });

        var noRouteProvider = CreateProvider(nullHandler, apiKey: "test-key-123");
        var noRouteRes = await noRouteProvider.EstimateOneToManyAsync(
            VnuOrigin, [ChuaBocDest], RouteTravelMode.Walk, new DateTimeOffset(FixedUtc, TimeSpan.Zero));
        Assert.Equal(RouteLegStatus.NoRoute, noRouteRes[0].Status);
        Assert.Null(noRouteRes[0].DurationMin);

        // 2. Timeout -> ROUTE_UNAVAILABLE + ghi ExternalAudit (không lộ tọa độ)
        var audit = new CaptureAudit();
        var timeoutHandler = new FakeHttpMessageHandler(_ => throw new TaskCanceledException("Simulated HTTP timeout"));
        var timeoutProvider = CreateProvider(timeoutHandler, apiKey: "test-key-123", audit: audit);
        var timeoutRes = await timeoutProvider.EstimateOneToManyAsync(
            VnuOrigin, [ChuaBocDest], RouteTravelMode.Moto, new DateTimeOffset(FixedUtc, TimeSpan.Zero));

        Assert.Equal(RouteLegStatus.RouteUnavailable, timeoutRes[0].Status);
        Assert.Null(timeoutRes[0].DurationMin);
        Assert.NotEmpty(audit.Logs);
        Assert.All(audit.Logs, l =>
        {
            Assert.DoesNotContain("21.0381", l.DetailsJson ?? string.Empty);
            Assert.DoesNotContain("105.7826", l.DetailsJson ?? string.Empty);
        });

        // 3. Thiếu khóa API -> ROUTE_UNAVAILABLE (không gọi HTTP, không fallback Haversine)
        var missingKeyAudit = new CaptureAudit();
        var unusedHandler = new FakeHttpMessageHandler(_ => throw new InvalidOperationException("Must not call HTTP"));
        var missingKeyProvider = CreateProvider(unusedHandler, apiKey: "", audit: missingKeyAudit);
        var missingRes = await missingKeyProvider.EstimateOneToManyAsync(
            VnuOrigin, [ChuaBocDest], RouteTravelMode.Moto, new DateTimeOffset(FixedUtc, TimeSpan.Zero));

        Assert.Equal(RouteLegStatus.RouteUnavailable, missingRes[0].Status);
        Assert.Null(missingRes[0].DurationMin);
        Assert.NotEmpty(missingKeyAudit.Logs);
    }

    [Fact]
    public async Task TrackAsiaRouteProvider_LiveSmokeTest_MotoAndWalk_ConfirmsSecondsMetersAndSourcesDestinations()
    {
        var apiKey = ResolveTrackAsiaApiKeyFromAppSettings();
        if (string.IsNullOrWhiteSpace(apiKey) || apiKey == "YOUR_TRACK_ASIA_API_KEY")
        {
            // Bỏ qua nhẹ nhàng nếu chạy trên CI hoàn toàn không có khóa TrackAsia
            return;
        }

        using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        var provider = new TrackAsiaRouteProvider(
            httpClient,
            Options.Create(new TrackAsiaSettings
            {
                BaseUrl = "https://maps.track-asia.com",
                ApiKey = apiKey,
                RouteTimeoutSeconds = 12,
                RouteCacheMinutes = 5
            }),
            new FixedClock(FixedUtc),
            NullLogger<TrackAsiaRouteProvider>.Instance);

        var motoResults = await provider.EstimateOneToManyAsync(
            VnuOrigin,
            [XuanThuyDest, ChuaBocDest],
            RouteTravelMode.Moto,
            new DateTimeOffset(FixedUtc, TimeSpan.Zero));

        Assert.Equal(2, motoResults.Count);
        Assert.All(motoResults, r =>
        {
            Assert.Equal(RouteLegStatus.Ok, r.Status);
            Assert.Equal(RouteEstimateBasis.Baseline, r.Basis);
            Assert.Equal("trackasia", r.Provider);
            Assert.True(r.DurationMin is >= 1 and <= 120);
            Assert.Equal(r.DurationMin, r.DurationLowMin);
            Assert.Equal(r.DurationMin, r.DurationHighMin);
            Assert.True(r.DistanceMeters is >= 100 and <= 30_000);
        });
        // ĐHQGHN -> Chùa Bộc (~7 km) phải lớn hơn ĐHQGHN -> Xuân Thủy (~0.7 km)
        Assert.True(motoResults[1].DistanceMeters > motoResults[0].DistanceMeters);
        Assert.True(motoResults[1].DurationMin >= motoResults[0].DurationMin);

        var walkResults = await provider.EstimateOneToManyAsync(
            VnuOrigin,
            [ChuaBocDest],
            RouteTravelMode.Walk,
            new DateTimeOffset(FixedUtc, TimeSpan.Zero));

        var walkToChuaBoc = Assert.Single(walkResults);
        Assert.Equal(RouteLegStatus.Ok, walkToChuaBoc.Status);
        // Đi bộ 7 km phải lâu hơn đáng kể so với đi xe máy 7 km (xác nhận đơn vị giây & profile walk thật!)
        Assert.True(walkToChuaBoc.DurationMin > motoResults[1].DurationMin);

        var returnResults = await provider.EstimateManyToOneAsync(
            [XuanThuyDest, ChuaBocDest],
            VnuOrigin,
            RouteTravelMode.Moto,
            new DateTimeOffset(FixedUtc, TimeSpan.Zero));
        Assert.Equal(2, returnResults.Count);
        Assert.All(returnResults, estimate =>
        {
            Assert.Equal(RouteLegStatus.Ok, estimate.Status);
            Assert.Equal(RouteEstimateBasis.Baseline, estimate.Basis);
            Assert.True(estimate.DurationMin is >= 1 and <= 120);
        });
        Assert.True(returnResults[1].DistanceMeters > returnResults[0].DistanceMeters);
    }

    private static TrackAsiaRouteProvider CreateProvider(
        HttpMessageHandler handler,
        string apiKey,
        ICacheService? cache = null,
        ISystemAudit? audit = null)
    {
        var httpClient = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };
        return new TrackAsiaRouteProvider(
            httpClient,
            Options.Create(new TrackAsiaSettings
            {
                BaseUrl = "https://maps.track-asia.com",
                ApiKey = apiKey,
                RouteTimeoutSeconds = 5,
                RouteCacheMinutes = 15
            }),
            new FixedClock(FixedUtc),
            NullLogger<TrackAsiaRouteProvider>.Instance,
            cache,
            audit);
    }

    private static string? ResolveTrackAsiaApiKeyFromAppSettings()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "CampusJob.API", "appsettings.json");
            if (File.Exists(candidate))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(candidate));
                if (doc.RootElement.TryGetProperty("TrackAsia", out var ta) &&
                    ta.TryGetProperty("ApiKey", out var keyEl))
                {
                    return keyEl.GetString();
                }
            }
            dir = dir.Parent;
        }
        return null;
    }

    private sealed class FixedClock(DateTime utcNow) : IClock
    {
        public DateTime UtcNow => utcNow;
    }

    private sealed class FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }

    private sealed class InMemoryTestCache : ICacheService
    {
        private readonly ConcurrentDictionary<string, string> _store = new();
        public int Count => _store.Count;

        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(_store.TryGetValue(key, out var raw) ? JsonSerializer.Deserialize<T>(raw) : default);

        public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
        {
            _store[key] = JsonSerializer.Serialize(value);
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
        {
            _store.TryRemove(key, out _);
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(_store.ContainsKey(key));
    }

    private sealed class CaptureAudit : ISystemAudit
    {
        public List<SystemLog> Logs { get; } = [];

        public Task WriteAsync(SystemLog log, CancellationToken cancellationToken = default)
        {
            Logs.Add(log);
            return Task.CompletedTask;
        }
    }

    private sealed class JourneyJobs(Job job) : IJobDiscoveryReadRepository
    {
        public Task<JobDiscoveryQueryCandidates> GetPublicDiscoveryCandidatesAsync(
            JobDiscoveryRepositoryQuery query, DateTime nowUtc, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<HashSet<long>> GetSavedJobIdsBySeekerAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Job>> GetJobsByIdsForJourneyAsync(IReadOnlyList<long> jobIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Job>>(jobIds.Contains(job.Id) ? [job] : []);
    }
}
