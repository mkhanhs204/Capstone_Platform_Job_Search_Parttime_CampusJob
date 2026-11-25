using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobDiscovery.DTOs;
using CampusJob.Application.Features.Jobs;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.JobDiscovery.Queries.GetAreaCounts;

public sealed class GetAreaCountsHandler
{
    private readonly IJobDiscoveryReadRepository _discoveryRepository;
    private readonly IClock _clock;

    public GetAreaCountsHandler(
        IJobDiscoveryReadRepository discoveryRepository,
        IClock? clock = null)
    {
        _discoveryRepository = discoveryRepository;
        _clock = clock ?? new UtcFallbackClock();
    }

    public async Task<Result<GetAreaCountsResponse>> HandleAsync(
        GetAreaCountsQuery query,
        CancellationToken cancellationToken = default)
    {
        query ??= new GetAreaCountsQuery();
        var provCode = string.IsNullOrWhiteSpace(query.ProvinceCode) ? "01" : query.ProvinceCode.Trim();
        var isLegacy = string.Equals(query.Level?.Trim(), "legacyDistrict", StringComparison.OrdinalIgnoreCase);
        var normalizedLevel = isLegacy ? "legacyDistrict" : "ward";

        var nowUtc = _clock.UtcNow;
        var catalog = await _discoveryRepository.GetAdminCatalogSnapshotAsync(provCode, cancellationToken);

        var filterWithProvince = (query.Filters ?? new JobDiscoveryFilterDto()) with
        {
            ProvinceCode = provCode,
            WardCode = null,
            LegacyDistrictCode = null,
            DistrictName = null,
            LegacyDistrictName = null
        };

        var criteria = JobDiscoveryEvaluator.BuildCriteria(
            JobDiscoveryGeoMode.AdminArea,
            filterWithProvince,
            includeAreaFilter: true,
            catalog: catalog);

        var candidates = await _discoveryRepository.GetPublicDiscoveryCandidatesAsync(
            new JobDiscoveryRepositoryQuery(criteria, null),
            nowUtc,
            cancellationToken);

        var validJobs = new List<(Domain.Entities.Job Job, JobCapacityEvaluation Capacity)>();
        foreach (var job in candidates.OnsiteJobs)
        {
            if (!JobPublicationRules.IsPublic(job, nowUtc) || !JobDiscoveryLocationRules.IsMappableOnsiteJob(job))
                continue;
            if (!JobSearchLocation.Matches(job, criteria) || !JobDiscoveryEvaluator.MatchesCommonFilters(job, criteria))
                continue;

            var cap = JobCapacityMetrics.Evaluate(job, criteria, nowUtc);
            if (cap.HasOpenTarget)
                validJobs.Add((job, cap));
        }

        var items = new List<AreaCountItemDto>();

        if (isLegacy)
        {
            var wardByCode = catalog.Wards.ToDictionary(w => w.Code, StringComparer.OrdinalIgnoreCase);
            var wardsByLegacy = catalog.WardLegacyDistricts
                .GroupBy(m => m.LegacyDistrictCode, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(x => x.WardCode).ToHashSet(StringComparer.OrdinalIgnoreCase),
                    StringComparer.OrdinalIgnoreCase);

            foreach (var dist in catalog.LegacyDistricts)
            {
                // P2-3: Dùng CHUNG bộ tiêu chí JobDiscoveryEvaluator.BuildCriteria + JobSearchLocation.Matches
                // với luồng tìm kiếm khi người dùng bấm chip để số đếm trên chip và kết quả bấm vào khớp 100%.
                var distCriteria = JobDiscoveryEvaluator.BuildCriteria(
                    JobDiscoveryGeoMode.AdminArea,
                    filterWithProvince with
                    {
                        LegacyDistrictCode = dist.Code,
                        LegacyDistrictName = dist.Name
                    },
                    includeAreaFilter: true,
                    catalog: catalog);

                var matched = validJobs
                    .Where(x => JobSearchLocation.Matches(x.Job, distCriteria))
                    .ToArray();

                if (matched.Length == 0)
                    continue;

                var lat = dist.LabelPoint?.Y ?? Math.Round(matched.Average(x => x.Job.Location.Y), 5);
                var lng = dist.LabelPoint?.X ?? Math.Round(matched.Average(x => x.Job.Location.X), 5);

                wardsByLegacy.TryGetValue(dist.Code, out var mappedWardSet);
                var mappedNames = mappedWardSet?
                    .Select(wc => wardByCode.TryGetValue(wc, out var w) ? w.Name : null)
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Take(3)
                    .ToArray() ?? [];

                var hint = mappedNames.Length > 0
                    ? $"Gồm {string.Join(", ", mappedNames)}"
                    : "Khu vực quận/huyện trước sáp nhập";

                items.Add(new AreaCountItemDto(
                    Code: dist.Code,
                    Name: dist.Name,
                    ProvinceCode: provCode,
                    SecondaryHint: hint,
                    Latitude: lat,
                    Longitude: lng,
                    JobCount: matched.Length,
                    OpenShiftCount: matched.Sum(x => x.Capacity.OpenShiftCount),
                    OpenVacancies: matched.Sum(x => x.Capacity.OpenVacancies)));
            }
        }
        else
        {
            var legacyByCode = catalog.LegacyDistricts.ToDictionary(d => d.Code, StringComparer.OrdinalIgnoreCase);
            var legacyByWard = catalog.WardLegacyDistricts
                .GroupBy(m => m.WardCode, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(x => x.IsPrimary)
                          .Select(x => legacyByCode.TryGetValue(x.LegacyDistrictCode, out var d) ? d.Name : null)
                          .Where(n => !string.IsNullOrWhiteSpace(n))
                          .Cast<string>()
                          .ToArray(),
                    StringComparer.OrdinalIgnoreCase);

            foreach (var ward in catalog.Wards)
            {
                // P2-3: Dùng CHUNG bộ tiêu chí JobDiscoveryEvaluator.BuildCriteria + JobSearchLocation.Matches
                // thay vì tự viết điều kiện tách rời so với khi bấm chip.
                var wardCriteria = JobDiscoveryEvaluator.BuildCriteria(
                    JobDiscoveryGeoMode.AdminArea,
                    filterWithProvince with
                    {
                        WardCode = ward.Code,
                        DistrictName = ward.Name
                    },
                    includeAreaFilter: true,
                    catalog: catalog);

                var matched = validJobs
                    .Where(x => JobSearchLocation.Matches(x.Job, wardCriteria))
                    .ToArray();

                if (matched.Length == 0)
                    continue;

                var lat = ward.LabelPoint?.Y ?? Math.Round(matched.Average(x => x.Job.Location.Y), 5);
                var lng = ward.LabelPoint?.X ?? Math.Round(matched.Average(x => x.Job.Location.X), 5);

                legacyByWard.TryGetValue(ward.Code, out var legacyNames);
                var hint = legacyNames is { Length: > 0 }
                    ? $"Trước đây thuộc {string.Join(", ", legacyNames)}"
                    : null;

                items.Add(new AreaCountItemDto(
                    Code: ward.Code,
                    Name: ward.Name,
                    ProvinceCode: provCode,
                    SecondaryHint: hint,
                    Latitude: lat,
                    Longitude: lng,
                    JobCount: matched.Length,
                    OpenShiftCount: matched.Sum(x => x.Capacity.OpenShiftCount),
                    OpenVacancies: matched.Sum(x => x.Capacity.OpenVacancies)));
            }
        }

        var sorted = items
            .OrderByDescending(x => x.JobCount)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return Result<GetAreaCountsResponse>.Success(new GetAreaCountsResponse(
            Level: normalizedLevel,
            ProvinceCode: provCode,
            EvaluatedAtUtc: nowUtc,
            Items: sorted));
    }

    private sealed class UtcFallbackClock : IClock
    {
        public DateTime UtcNow => DateTime.UtcNow;
    }
}
