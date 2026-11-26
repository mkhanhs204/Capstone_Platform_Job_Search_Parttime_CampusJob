using System.Globalization;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.JobDiscovery.DTOs;
using CampusJob.Application.Features.Jobs;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Recruiters.Verification;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using CampusJob.Domain.Services;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Application.Features.JobDiscovery;

internal sealed record EvaluatedDiscoveryJob(
    Job Job,
    JobCapacityEvaluation Capacity,
    JobSummaryDto Summary,
    decimal EquivalentHourlyRate,
    double FeaturedScore,
    string LocationKey,
    double RoundedLat,
    double RoundedLng,
    double? RawDistanceKm);

internal sealed record JobDiscoveryEvaluationSnapshot(
    string Mode,
    AppliedDiscoveryScopeDto AppliedScope,
    JobDiscoveryTotalsDto Totals,
    IReadOnlyList<MapLocationPinDto> Locations,
    IReadOnlyList<MapGridCellDto>? Grid,
    IReadOnlyList<JobSummaryDto> SortedItems,
    ILookup<string, EvaluatedDiscoveryJob> ItemsByLocationKey);

internal static class JobDiscoveryEvaluator
{
    public const int DefaultMaxPointLocations = 3000;

    public static JobSearchCriteriaDto BuildCriteria(
        JobDiscoveryGeoMode geoMode,
        JobDiscoveryFilterDto? filters,
        bool includeAreaFilter,
        AdminCatalogSnapshot? catalog = null)
    {
        if (filters is null)
            return new JobSearchCriteriaDto();

        var cleanedCategories = filters.CategoryIds?
            .Where(id => id > 0)
            .Distinct()
            .ToArray();

        var isAdminMode = includeAreaFilter && geoMode == JobDiscoveryGeoMode.AdminArea;

        string? provCode = isAdminMode && !string.IsNullOrWhiteSpace(filters.ProvinceCode)
            ? filters.ProvinceCode.Trim()
            : null;

        string? resolvedProvince = isAdminMode
            ? JobSearchLocation.ResolveProvinceName(
                provCode,
                filters.ProvinceName ?? catalog?.Provinces.FirstOrDefault(p => p.Code == provCode)?.Name)
            : null;

        string? wardCode = isAdminMode && !string.IsNullOrWhiteSpace(filters.WardCode)
            ? filters.WardCode.Trim()
            : null;

        string? legacyCode = isAdminMode && string.IsNullOrEmpty(wardCode) && !string.IsNullOrWhiteSpace(filters.LegacyDistrictCode)
            ? filters.LegacyDistrictCode.Trim()
            : null;

        string? resolvedDistrict = isAdminMode
            ? (!string.IsNullOrWhiteSpace(filters.DistrictName)
                ? filters.DistrictName.Trim()
                : catalog?.Wards.FirstOrDefault(w => w.Code == wardCode)?.Name)
            : null;

        string? resolvedLegacyName = isAdminMode
            ? (!string.IsNullOrWhiteSpace(filters.LegacyDistrictName)
                ? filters.LegacyDistrictName.Trim()
                : catalog?.LegacyDistricts.FirstOrDefault(d => d.Code == legacyCode)?.Name)
            : null;

        HashSet<string>? mappedWards = null;
        if (isAdminMode && !string.IsNullOrEmpty(legacyCode) && catalog is not null)
        {
            mappedWards = catalog.WardLegacyDistricts
                .Where(m => string.Equals(m.LegacyDistrictCode, legacyCode, StringComparison.OrdinalIgnoreCase))
                .Select(m => m.WardCode)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        return new JobSearchCriteriaDto(
            Keyword: string.IsNullOrWhiteSpace(filters.Keyword) ? null : filters.Keyword.Trim(),
            CategoryId: cleanedCategories is { Length: 1 } ? cleanedCategories[0] : null,
            CategoryIds: cleanedCategories is { Length: > 0 } ? cleanedCategories : null,
            MinSalary: filters.MinSalary,
            MaxSalary: filters.MaxSalary,
            Urgent: filters.Urgent,
            WorkDate: filters.WorkDate,
            StartTime: filters.StartTime,
            EndTime: filters.EndTime,
            JobType: filters.JobType,
            IsRemote: null,
            ProvinceName: resolvedProvince,
            DistrictName: resolvedDistrict,
            SalaryType: filters.SalaryType,
            ProvinceCode: provCode,
            WardCode: wardCode,
            LegacyDistrictCode: legacyCode,
            LegacyDistrictName: resolvedLegacyName,
            MappedWardCodes: mappedWards);
    }

    public static JobDiscoveryEvaluationSnapshot Evaluate(
        IReadOnlyList<Job> onsiteCandidates,
        IReadOnlyList<Job> remoteCandidates,
        JobDiscoveryGeoMode geoMode,
        ViewportBoundsDto? viewport,
        RadiusCenterDto? radiusCenter,
        JobDiscoveryFilterDto? filters,
        HashSet<long> savedJobIds,
        string? sortBy,
        string? sortOrder,
        DateTime nowUtc,
        AdminCatalogSnapshot? catalog = null,
        double? zoom = null,
        bool forceGridMode = false,
        int? maxPointLocations = null)
    {
        var onsiteCriteria = BuildCriteria(geoMode, filters, includeAreaFilter: true, catalog);
        var remoteCriteria = BuildCriteria(geoMode, filters, includeAreaFilter: false, catalog);

        GeoLocation? originGeo = geoMode == JobDiscoveryGeoMode.Radius && radiusCenter is not null
            ? new GeoLocation(radiusCenter.Latitude, radiusCenter.Longitude)
            : null;

        var matchedOnsite = new List<EvaluatedDiscoveryJob>(onsiteCandidates.Count);

        foreach (var job in onsiteCandidates)
        {
            if (!JobPublicationRules.IsPublic(job, nowUtc))
                continue;

            if (!JobDiscoveryLocationRules.IsMappableOnsiteJob(job))
                continue;

            var lat = job.Location.Y;
            var lng = job.Location.X;
            double? rawDistanceKm = null;

            if (geoMode == JobDiscoveryGeoMode.Viewport)
            {
                if (viewport is null || !JobDiscoveryLocationRules.IsInsideViewport(lat, lng, viewport))
                    continue;
            }
            else if (geoMode == JobDiscoveryGeoMode.Radius)
            {
                if (originGeo is null || radiusCenter is null)
                    continue;

                var jobGeo = new GeoLocation(lat, lng);
                rawDistanceKm = originGeo.CalculateDistanceKm(jobGeo);

                // BR-JMAP-03: So sánh bán kính trên khoảng cách double gốc TRƯỚC KHI tính totals, points, grid hay làm tròn hiển thị!
                if (!JobDiscoveryLocationRules.IsWithinRadius(rawDistanceKm.Value, radiusCenter.RadiusKm))
                    continue;
            }
            else if (geoMode == JobDiscoveryGeoMode.AdminArea)
            {
                if (!JobSearchLocation.Matches(job, onsiteCriteria))
                    continue;
            }

            if (!MatchesCommonFilters(job, onsiteCriteria))
                continue;

            var capacity = JobCapacityMetrics.Evaluate(job, onsiteCriteria, nowUtc);
            if (!capacity.HasOpenTarget)
                continue;

            var (rLat, rLng, locKey) = JobDiscoveryLocationRules.BuildLocationKey(lat, lng);
            var eqHourly = SalaryNormalizer.CalculateEquivalentHourlyRate(job);
            var displayDistanceKm = rawDistanceKm.HasValue ? Math.Round(rawDistanceKm.Value, 2) : (double?)null;
            var summary = BuildSummaryDto(job, capacity, savedJobIds, displayDistanceKm);

            matchedOnsite.Add(new EvaluatedDiscoveryJob(
                Job: job,
                Capacity: capacity,
                Summary: summary,
                EquivalentHourlyRate: eqHourly,
                FeaturedScore: job.FeaturedScore,
                LocationKey: locKey,
                RoundedLat: rLat,
                RoundedLng: rLng,
                RawDistanceKm: rawDistanceKm));
        }

        var remoteJobCount = 0;
        foreach (var remoteJob in remoteCandidates)
        {
            if (!remoteJob.IsRemote || !JobPublicationRules.IsPublic(remoteJob, nowUtc))
                continue;

            if (!MatchesCommonFilters(remoteJob, remoteCriteria))
                continue;

            var capacity = JobCapacityMetrics.Evaluate(remoteJob, remoteCriteria, nowUtc);
            if (capacity.HasOpenTarget)
                remoteJobCount++;
        }

        var sortedOnsite = SortEvaluatedJobs(matchedOnsite, sortBy, sortOrder, geoMode);
        var byLocation = sortedOnsite.ToLookup(x => x.LocationKey, StringComparer.Ordinal);

        var locations = new List<MapLocationPinDto>();
        var totalOpenShifts = 0;
        var totalOpenVacancies = 0;

        foreach (var group in byLocation)
        {
            var groupItems = group
                .OrderByDescending(x => x.Job.Urgent)
                .ThenByDescending(x => x.FeaturedScore)
                .ThenByDescending(x => x.Job.CreatedAtUtc)
                .ThenByDescending(x => x.Job.Id)
                .ToArray();

            var lead = groupItems[0];
            var jobCount = groupItems.Length;
            var locOpenShifts = groupItems.Sum(x => x.Capacity.OpenShiftCount);
            var locOpenVacancies = groupItems.Sum(x => x.Capacity.OpenVacancies);

            totalOpenShifts += locOpenShifts;
            totalOpenVacancies += locOpenVacancies;

            var hourlySalaries = groupItems
                .Where(x => x.Job.SalaryType == SalaryType.Hourly && x.Job.Salary is > 0)
                .Select(x => x.Job.Salary!.Value)
                .ToArray();

            decimal? minHourly = hourlySalaries.Length > 0 ? hourlySalaries.Min() : null;

            var primarySalaryDisplay = jobCount == 1
                ? JobDiscoverySalaryFormatter.FormatCompact(lead.Job.Salary, lead.Job.SalaryType)
                : minHourly.HasValue
                    ? $"{jobCount} việc · từ {JobDiscoverySalaryFormatter.FormatCompactAmount(minHourly.Value)}/giờ"
                    : $"{jobCount} việc tại đây";

            var baseName = !string.IsNullOrWhiteSpace(lead.Summary.CompanyName)
                ? lead.Summary.CompanyName
                : lead.Job.Title;

            var label = jobCount == 1 ? baseName : $"{baseName} (+{jobCount - 1})";

            var minRawDist = groupItems
                .Where(x => x.RawDistanceKm.HasValue)
                .Select(x => x.RawDistanceKm!.Value)
                .DefaultIfEmpty(double.NaN)
                .Min();

            var displayPinDist = double.IsNaN(minRawDist) ? (double?)null : Math.Round(minRawDist, 2);
            var hasVerifiedPin = groupItems.Any(x => x.Job.LocationSource == JobLocationSource.RecruiterConfirmedPin);
            var primarySource = hasVerifiedPin
                ? JobLocationSource.RecruiterConfirmedPin
                : groupItems.Any(x => x.Job.LocationSource == JobLocationSource.GeocodedAddress)
                    ? JobLocationSource.GeocodedAddress
                    : JobLocationSource.LegacyUnverified;

            var previews = groupItems
                .Take(3)
                .Select(x => new MapPinJobPreviewDto(
                    JobId: x.Job.Id,
                    Title: x.Job.Title,
                    CompanyName: x.Summary.CompanyName,
                    JobType: x.Job.JobType,
                    Urgent: x.Job.Urgent,
                    IsCompanyVerified: x.Summary.IsCompanyVerified,
                    SalaryAmount: x.Job.Salary,
                    SalaryType: x.Job.SalaryType,
                    SalaryDisplay: JobDiscoverySalaryFormatter.FormatCompact(x.Job.Salary, x.Job.SalaryType),
                    OpenShiftCount: x.Capacity.OpenShiftCount,
                    OpenVacancies: x.Capacity.OpenVacancies))
                .ToArray();

            locations.Add(new MapLocationPinDto(
                LocationKey: group.Key,
                Latitude: lead.RoundedLat,
                Longitude: lead.RoundedLng,
                Label: label,
                Address: lead.Job.Address,
                JobCount: jobCount,
                OpenShiftCount: locOpenShifts,
                OpenVacancies: locOpenVacancies,
                MinHourly: minHourly,
                PrimarySalaryDisplay: primarySalaryDisplay,
                PrimaryJobType: lead.Job.JobType,
                HasUrgent: groupItems.Any(x => x.Job.Urgent),
                VerifiedAny: groupItems.Any(x => x.Summary.IsCompanyVerified),
                PreviewJobs: previews,
                DistanceKm: displayPinDist,
                PrimaryLocationSource: primarySource,
                HasVerifiedPin: hasVerifiedPin,
                WardCode: lead.Job.WardCode,
                LegacyDistrictCode: lead.Job.LegacyDistrictCode));
        }

        var totals = new JobDiscoveryTotalsDto(
            LocationCount: locations.Count,
            JobCount: sortedOnsite.Count,
            OpenShiftCount: totalOpenShifts,
            OpenVacancies: totalOpenVacancies,
            RemoteJobCount: remoteJobCount);

        var threshold = maxPointLocations is > 0 ? maxPointLocations.Value : DefaultMaxPointLocations;
        var useGrid = forceGridMode || locations.Count > threshold;
        IReadOnlyList<MapGridCellDto>? grid = useGrid
            ? BuildGridCells(sortedOnsite, zoom)
            : null;

        var scope = BuildAppliedScope(geoMode, viewport, radiusCenter, filters, onsiteCriteria);

        return new JobDiscoveryEvaluationSnapshot(
            Mode: useGrid ? "grid" : "points",
            AppliedScope: scope,
            Totals: totals,
            Locations: locations,
            Grid: grid,
            SortedItems: sortedOnsite.Select(x => x.Summary).ToArray(),
            ItemsByLocationKey: byLocation);
    }

    public static IReadOnlyList<MapGridCellDto> BuildGridCells(
        IReadOnlyList<EvaluatedDiscoveryJob> matchedJobs,
        double? zoom)
    {
        if (matchedJobs.Count == 0)
            return [];

        var z = zoom ?? 12.0;
        var cellDeg = z switch
        {
            < 9.5 => 0.08,
            < 11.5 => 0.035,
            < 13.5 => 0.015,
            < 15.0 => 0.006,
            _ => 0.0025
        };

        // P2-5: Gom theo LocationKey (tọa độ đại diện đã làm tròn) TRƯỚC rồi mới gán mỗi địa điểm
        // vào đúng 1 ô lưới — đảm bảo sum(grid.LocationCount) == totals.LocationCount ở mọi mức zoom.
        var locationBuckets = matchedJobs
            .GroupBy(item => item.LocationKey, StringComparer.Ordinal)
            .Select(g =>
            {
                var groupItems = g.ToArray();
                var canonicalLat = groupItems[0].RoundedLat;
                var canonicalLng = groupItems[0].RoundedLng;
                var latIdx = (long)Math.Floor(canonicalLat / cellDeg);
                var lngIdx = (long)Math.Floor(canonicalLng / cellDeg);
                return (
                    LocationKey: g.Key,
                    Lat: canonicalLat,
                    Lng: canonicalLng,
                    LatIdx: latIdx,
                    LngIdx: lngIdx,
                    Items: groupItems);
            })
            .ToArray();

        var groups = locationBuckets.GroupBy(bucket => (bucket.LatIdx, bucket.LngIdx));

        var cells = new List<MapGridCellDto>();
        foreach (var g in groups)
        {
            var buckets = g.ToArray();
            var items = buckets.SelectMany(b => b.Items).ToArray();
            var avgLat = Math.Round(items.Average(x => x.RoundedLat), 5, MidpointRounding.AwayFromZero);
            var avgLng = Math.Round(items.Average(x => x.RoundedLng), 5, MidpointRounding.AwayFromZero);
            var minLat = g.Key.LatIdx * cellDeg;
            var minLng = g.Key.LngIdx * cellDeg;
            var maxLat = minLat + cellDeg;
            var maxLng = minLng + cellDeg;

            var jobCount = items.Length;
            var locCount = buckets.Length;
            var shiftCount = items.Sum(x => x.Capacity.OpenShiftCount);
            var vacancies = items.Sum(x => x.Capacity.OpenVacancies);

            var hourlySalaries = items
                .Where(x => x.Job.SalaryType == SalaryType.Hourly && x.Job.Salary is > 0)
                .Select(x => x.Job.Salary!.Value)
                .ToArray();
            decimal? minHourly = hourlySalaries.Length > 0 ? hourlySalaries.Min() : null;

            var salaryDisplay = minHourly.HasValue
                ? $"{jobCount} việc · từ {JobDiscoverySalaryFormatter.FormatCompactAmount(minHourly.Value)}/giờ"
                : $"{jobCount} việc";

            var cellKey = string.Create(CultureInfo.InvariantCulture, $"grid:{g.Key.LatIdx}:{g.Key.LngIdx}");

            cells.Add(new MapGridCellDto(
                CellKey: cellKey,
                Latitude: avgLat,
                Longitude: avgLng,
                MinLat: Math.Round(minLat, 5),
                MinLng: Math.Round(minLng, 5),
                MaxLat: Math.Round(maxLat, 5),
                MaxLng: Math.Round(maxLng, 5),
                JobCount: jobCount,
                LocationCount: locCount,
                OpenShiftCount: shiftCount,
                OpenVacancies: vacancies,
                MinHourly: minHourly,
                PrimarySalaryDisplay: salaryDisplay,
                HasUrgent: items.Any(x => x.Job.Urgent)));
        }

        return cells
            .OrderByDescending(c => c.JobCount)
            .ThenBy(c => c.CellKey, StringComparer.Ordinal)
            .ToArray();
    }

    internal static bool MatchesCommonFilters(Job job, JobSearchCriteriaDto criteria)
    {
        if (!string.IsNullOrWhiteSpace(criteria.Keyword))
        {
            var kw = criteria.Keyword.Trim();
            var companyName = job.Recruiter?.CompanyName ?? string.Empty;
            var hit = job.Title.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || job.Description.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || job.Address.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || companyName.Contains(kw, StringComparison.OrdinalIgnoreCase);
            if (!hit) return false;
        }

        if (criteria.CategoryIds is { Count: > 0 })
        {
            if (!criteria.CategoryIds.Contains(job.CategoryId))
                return false;
        }
        else if (criteria.CategoryId is > 0 && job.CategoryId != criteria.CategoryId.Value)
        {
            return false;
        }

        if (criteria.JobType.HasValue && job.JobType != criteria.JobType.Value)
            return false;

        if (criteria.Urgent.HasValue && job.Urgent != criteria.Urgent.Value)
            return false;

        if (!JobSearchSalary.Matches(job, criteria))
            return false;

        return true;
    }

    public static List<EvaluatedDiscoveryJob> SortEvaluatedJobs(
        List<EvaluatedDiscoveryJob> items,
        string? sortBy,
        string? sortOrder,
        JobDiscoveryGeoMode geoMode = JobDiscoveryGeoMode.AdminArea)
    {
        var isAsc = string.Equals(sortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        var normalizedSort = sortBy?.Trim().ToLowerInvariant();

        if (normalizedSort == "distance" && geoMode == JobDiscoveryGeoMode.Radius)
        {
            return items
                .OrderBy(x => x.RawDistanceKm ?? double.MaxValue)
                .ThenByDescending(x => x.Job.Urgent)
                .ThenByDescending(x => x.Job.Id)
                .ToList();
        }

        return normalizedSort switch
        {
            "salary" => isAsc
                ? items.OrderByDescending(x => x.Job.Urgent)
                    .ThenBy(x => x.EquivalentHourlyRate)
                    .ThenByDescending(x => x.Job.Id)
                    .ToList()
                : items.OrderByDescending(x => x.Job.Urgent)
                    .ThenByDescending(x => x.EquivalentHourlyRate)
                    .ThenByDescending(x => x.Job.Id)
                    .ToList(),

            "featured" => items
                .OrderByDescending(x => x.FeaturedScore)
                .ThenByDescending(x => x.Job.Urgent)
                .ThenByDescending(x => x.Job.CreatedAtUtc)
                .ThenByDescending(x => x.Job.Id)
                .ToList(),

            _ => isAsc
                ? items.OrderByDescending(x => x.Job.Urgent)
                    .ThenBy(x => x.Job.CreatedAtUtc)
                    .ThenByDescending(x => x.Job.Id)
                    .ToList()
                : items.OrderByDescending(x => x.Job.Urgent)
                    .ThenByDescending(x => x.Job.CreatedAtUtc)
                    .ThenByDescending(x => x.Job.Id)
                    .ToList()
        };
    }

    private static AppliedDiscoveryScopeDto BuildAppliedScope(
        JobDiscoveryGeoMode geoMode,
        ViewportBoundsDto? viewport,
        RadiusCenterDto? radiusCenter,
        JobDiscoveryFilterDto? filters,
        JobSearchCriteriaDto resolvedCriteria)
    {
        if (geoMode == JobDiscoveryGeoMode.Viewport)
        {
            return new AppliedDiscoveryScopeDto(
                GeoMode: JobDiscoveryGeoMode.Viewport,
                ScopeLabel: "Khung bản đồ đang chọn",
                Viewport: viewport);
        }

        if (geoMode == JobDiscoveryGeoMode.Radius && radiusCenter is not null)
        {
            var centerText = !string.IsNullOrWhiteSpace(radiusCenter.CenterLabel)
                ? radiusCenter.CenterLabel.Trim()
                : "Điểm đã chọn";
            var radText = radiusCenter.RadiusKm % 1 == 0
                ? $"{radiusCenter.RadiusKm:F0} km"
                : $"{radiusCenter.RadiusKm:0.#} km";

            return new AppliedDiscoveryScopeDto(
                GeoMode: JobDiscoveryGeoMode.Radius,
                ScopeLabel: $"Quanh {centerText} · {radText}",
                RadiusCenter: radiusCenter);
        }

        var prov = resolvedCriteria.ProvinceName;
        var wardOrDist = resolvedCriteria.DistrictName;
        var legacyDist = resolvedCriteria.LegacyDistrictName;

        string label;
        if (!string.IsNullOrWhiteSpace(wardOrDist) && !string.IsNullOrWhiteSpace(prov))
            label = $"{wardOrDist}, {prov}";
        else if (!string.IsNullOrWhiteSpace(legacyDist) && !string.IsNullOrWhiteSpace(prov))
            label = $"Khu vực {legacyDist} (cũ), {prov}";
        else if (!string.IsNullOrWhiteSpace(prov))
            label = prov;
        else if (!string.IsNullOrWhiteSpace(wardOrDist))
            label = wardOrDist;
        else if (!string.IsNullOrWhiteSpace(legacyDist))
            label = $"Khu vực {legacyDist} (cũ)";
        else
            label = "Toàn quốc";

        return new AppliedDiscoveryScopeDto(
            GeoMode: JobDiscoveryGeoMode.AdminArea,
            ScopeLabel: label,
            Viewport: null,
            ProvinceCode: resolvedCriteria.ProvinceCode,
            ProvinceName: prov,
            WardCode: resolvedCriteria.WardCode,
            DistrictName: wardOrDist,
            RadiusCenter: null,
            LegacyDistrictCode: resolvedCriteria.LegacyDistrictCode,
            LegacyDistrictName: legacyDist);
    }

    private static JobSummaryDto BuildSummaryDto(
        Job job,
        JobCapacityEvaluation capacity,
        HashSet<long> savedJobIds,
        double? distanceKm)
    {
        var nextShift = capacity.NextOccurrence;
        return new JobSummaryDto(
            Id: job.Id,
            Title: job.Title,
            CompanyName: job.Recruiter?.CompanyName ?? string.Empty,
            CompanyAvatarUrl: job.Recruiter?.LogoUrl ?? job.Recruiter?.User?.AvatarUrl,
            CategoryId: job.CategoryId,
            CategoryName: job.Category?.Name ?? string.Empty,
            Address: job.Address,
            Latitude: job.Location?.Y ?? 0,
            Longitude: job.Location?.X ?? 0,
            SalaryPerHour: job.Salary,
            Urgent: job.Urgent,
            DistanceKm: distanceKm,
            NextWorkDate: nextShift?.WorkDate,
            NextStartTime: nextShift?.StartTime,
            NextEndTime: nextShift?.EndTime,
            AvailableShiftsCount: capacity.AvailableTargetCount,
            MatchScore: null,
            IsSaved: savedJobIds.Contains(job.Id),
            CreatedAtUtc: job.CreatedAtUtc)
        {
            JobType = job.JobType,
            IsRemote = job.IsRemote,
            CoverImageUrl = job.CoverImageUrl,
            Deadline = ApplicationWorkMapping.AsUtc(job.Deadline),
            SalaryType = job.SalaryType,
            IsCompanyVerified = job.Recruiter?.IsVerified ?? false,
            VerifiedEmployerType = RecruiterVerificationRules.ToEmployerTypeCode(job.Recruiter?.VerifiedEmployerType),
            VerificationBadgeLabel = RecruiterVerificationRules.GetBadgeLabel(
                job.Recruiter?.IsVerified ?? false,
                job.Recruiter?.VerifiedEmployerType)
        };
    }
}
