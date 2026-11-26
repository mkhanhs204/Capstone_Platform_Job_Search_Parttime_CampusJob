using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobDiscovery.DTOs;
using CampusJob.Application.Features.Jobs.DTOs;

namespace CampusJob.Application.Features.JobDiscovery.Queries.SearchJobDiscovery;

public sealed class SearchJobDiscoveryHandler
{
    private readonly IJobDiscoveryReadRepository _discoveryRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;

    public SearchJobDiscoveryHandler(
        IJobDiscoveryReadRepository discoveryRepository,
        ICurrentUser currentUser,
        IClock? clock = null)
    {
        _discoveryRepository = discoveryRepository;
        _currentUser = currentUser;
        _clock = clock ?? new UtcFallbackClock();
    }

    public async Task<Result<SearchJobDiscoveryResponse>> HandleAsync(
        SearchJobDiscoveryRequest request,
        CancellationToken cancellationToken = default)
    {
        request ??= new SearchJobDiscoveryRequest();

        if (request.GeoMode == JobDiscoveryGeoMode.Radius)
        {
            if (!JobDiscoveryLocationRules.TryValidateRadius(request.RadiusCenter, out var radiusError))
            {
                throw new ValidationException("radiusCenter", radiusError!);
            }
        }
        else if (request.GeoMode == JobDiscoveryGeoMode.Viewport)
        {
            if (!JobDiscoveryLocationRules.TryValidateViewport(request.Viewport, out var viewportError))
            {
                throw new ValidationException("viewport", viewportError!);
            }
        }

        if (request.Filters is { MinSalary: > 0, MaxSalary: > 0 } f && f.MinSalary > f.MaxSalary)
        {
            throw new ValidationException("salary", "Mức lương tối thiểu không được lớn hơn mức lương tối đa.");
        }

        var page = request.Page < 1 ? 1 : request.Page;
        var pageSize = request.PageSize switch
        {
            < 1 => 10,
            > 50 => 50,
            _ => request.PageSize
        };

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

        ViewportBoundsDto? sqlEnvelope = request.GeoMode switch
        {
            JobDiscoveryGeoMode.Viewport => request.Viewport,
            JobDiscoveryGeoMode.Radius when request.RadiusCenter is { } rc =>
                JobDiscoveryLocationRules.ComputeRadiusBoundingBox(rc.Latitude, rc.Longitude, rc.RadiusKm),
            _ => null
        };

        var repoQuery = new JobDiscoveryRepositoryQuery(
            Criteria: repoCriteria,
            OnsiteViewport: sqlEnvelope);

        var candidates = await _discoveryRepository.GetPublicDiscoveryCandidatesAsync(
            repoQuery,
            nowUtc,
            cancellationToken);

        var savedJobIds = new HashSet<long>();
        if (_currentUser.IsAuthenticated && !string.IsNullOrWhiteSpace(_currentUser.UserId))
        {
            savedJobIds = await _discoveryRepository.GetSavedJobIdsBySeekerAsync(_currentUser.UserId, cancellationToken);
        }

        var snapshot = JobDiscoveryEvaluator.Evaluate(
            onsiteCandidates: candidates.OnsiteJobs,
            remoteCandidates: candidates.RemoteJobs,
            geoMode: request.GeoMode,
            viewport: request.Viewport,
            radiusCenter: request.RadiusCenter,
            filters: request.Filters,
            savedJobIds: savedJobIds,
            sortBy: request.SortBy,
            sortOrder: request.SortOrder,
            nowUtc: nowUtc,
            catalog: catalog,
            zoom: request.Zoom,
            forceGridMode: request.ForceGridMode,
            maxPointLocations: request.MaxPointLocations);

        var pagedItems = snapshot.SortedItems
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToArray();

        var listPage = new PaginatedResult<JobSummaryDto>(
            pagedItems,
            snapshot.SortedItems.Count,
            page,
            pageSize);

        var includeMap = request.IncludeMapFeatures;
        var isGrid = snapshot.Mode == "grid";

        return Result<SearchJobDiscoveryResponse>.Success(new SearchJobDiscoveryResponse(
            Mode: snapshot.Mode,
            EvaluatedAtUtc: nowUtc,
            AppliedScope: snapshot.AppliedScope,
            Totals: snapshot.Totals,
            Locations: includeMap ? (isGrid ? [] : snapshot.Locations) : null,
            ListPage: listPage,
            Grid: includeMap && isGrid ? snapshot.Grid : null));
    }

    private sealed class UtcFallbackClock : IClock
    {
        public DateTime UtcNow => DateTime.UtcNow;
    }
}
