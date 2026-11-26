using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobDiscovery.DTOs;

namespace CampusJob.Application.Features.JobDiscovery.Queries.GetLocationJobs;

public sealed class GetLocationJobsHandler
{
    private readonly IJobDiscoveryReadRepository _discoveryRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;

    public GetLocationJobsHandler(
        IJobDiscoveryReadRepository discoveryRepository,
        ICurrentUser currentUser,
        IClock? clock = null)
    {
        _discoveryRepository = discoveryRepository;
        _currentUser = currentUser;
        _clock = clock ?? new UtcFallbackClock();
    }

    public async Task<Result<GetLocationJobsResponse>> HandleAsync(
        GetLocationJobsRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!JobDiscoveryLocationRules.TryParseLocationKey(
                request.LocationKey,
                out var roundedLat,
                out var roundedLng,
                out var normalizedKey))
        {
            throw new ValidationException("locationKey", "Khóa địa điểm (locationKey) không hợp lệ.");
        }

        if (request.GeoMode == JobDiscoveryGeoMode.Viewport &&
            !JobDiscoveryLocationRules.TryValidateViewport(request.Viewport, out var viewportError))
        {
            throw new ValidationException("viewport", viewportError!);
        }

        if (request.GeoMode == JobDiscoveryGeoMode.Radius &&
            !JobDiscoveryLocationRules.TryValidateRadius(request.RadiusCenter, out var radiusError))
        {
            throw new ValidationException("radiusCenter", radiusError!);
        }

        var nowUtc = _clock.UtcNow;

        AdminCatalogSnapshot? catalog = null;
        if (request.GeoMode == JobDiscoveryGeoMode.AdminArea &&
            request.Filters is not null &&
            (!string.IsNullOrWhiteSpace(request.Filters.WardCode) ||
             !string.IsNullOrWhiteSpace(request.Filters.LegacyDistrictCode) ||
             !string.IsNullOrWhiteSpace(request.Filters.ProvinceCode)))
        {
            catalog = await _discoveryRepository.GetAdminCatalogSnapshotAsync(
                request.Filters.ProvinceCode,
                cancellationToken);
        }

        var repoCriteria = JobDiscoveryEvaluator.BuildCriteria(
            request.GeoMode,
            request.Filters,
            includeAreaFilter: request.GeoMode == JobDiscoveryGeoMode.AdminArea,
            catalog: catalog);

        var pinEnvelope = new ViewportBoundsDto(
            MinLat: Math.Max(-90.0, roundedLat - 0.002),
            MinLng: Math.Max(-180.0, roundedLng - 0.002),
            MaxLat: Math.Min(90.0, roundedLat + 0.002),
            MaxLng: Math.Min(180.0, roundedLng + 0.002));

        var effectiveViewport = request.GeoMode switch
        {
            JobDiscoveryGeoMode.Viewport when request.Viewport is not null =>
                IntersectViewports(request.Viewport, pinEnvelope),
            JobDiscoveryGeoMode.Radius when request.RadiusCenter is { } rc =>
                IntersectViewports(
                    JobDiscoveryLocationRules.ComputeRadiusBoundingBox(rc.Latitude, rc.Longitude, rc.RadiusKm),
                    pinEnvelope),
            _ => pinEnvelope
        };

        if (effectiveViewport.MinLat > effectiveViewport.MaxLat || effectiveViewport.MinLng > effectiveViewport.MaxLng)
        {
            return Result<GetLocationJobsResponse>.Success(new GetLocationJobsResponse(
                LocationKey: normalizedKey,
                Latitude: roundedLat,
                Longitude: roundedLng,
                JobCount: 0,
                OpenShiftCount: 0,
                OpenVacancies: 0,
                Items: []));
        }

        var candidates = await _discoveryRepository.GetPublicDiscoveryCandidatesAsync(
            new JobDiscoveryRepositoryQuery(repoCriteria, effectiveViewport),
            nowUtc,
            cancellationToken);

        var savedJobIds = new HashSet<long>();
        if (_currentUser.IsAuthenticated && !string.IsNullOrWhiteSpace(_currentUser.UserId))
        {
            savedJobIds = await _discoveryRepository.GetSavedJobIdsBySeekerAsync(_currentUser.UserId, cancellationToken);
        }

        var snapshot = JobDiscoveryEvaluator.Evaluate(
            onsiteCandidates: candidates.OnsiteJobs,
            remoteCandidates: [],
            geoMode: request.GeoMode,
            viewport: request.Viewport,
            radiusCenter: request.RadiusCenter,
            filters: request.Filters,
            savedJobIds: savedJobIds,
            sortBy: request.SortBy,
            sortOrder: request.SortOrder,
            nowUtc: nowUtc,
            catalog: catalog);

        var matched = snapshot.ItemsByLocationKey[normalizedKey].ToArray();

        return Result<GetLocationJobsResponse>.Success(new GetLocationJobsResponse(
            LocationKey: normalizedKey,
            Latitude: roundedLat,
            Longitude: roundedLng,
            JobCount: matched.Length,
            OpenShiftCount: matched.Sum(x => x.Capacity.OpenShiftCount),
            OpenVacancies: matched.Sum(x => x.Capacity.OpenVacancies),
            Items: matched.Select(x => x.Summary).ToArray()));
    }

    private static ViewportBoundsDto IntersectViewports(ViewportBoundsDto a, ViewportBoundsDto b) =>
        new(
            MinLat: Math.Max(a.MinLat, b.MinLat),
            MinLng: Math.Max(a.MinLng, b.MinLng),
            MaxLat: Math.Min(a.MaxLat, b.MaxLat),
            MaxLng: Math.Min(a.MaxLng, b.MaxLng));

    private sealed class UtcFallbackClock : IClock
    {
        public DateTime UtcNow => DateTime.UtcNow;
    }
}
