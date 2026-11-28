using System.Text.Json.Serialization;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobDiscovery.DTOs;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum JobDiscoveryGeoMode
{
    AdminArea = 0,
    Viewport = 1,
    Radius = 2
}

public sealed record ViewportBoundsDto(
    double MinLat,
    double MinLng,
    double MaxLat,
    double MaxLng);

public sealed record RadiusCenterDto(
    double Latitude,
    double Longitude,
    double RadiusKm = 3.0,
    string? CenterLabel = null,
    string? OriginKind = null);

public sealed record JobDiscoveryFilterDto(
    string? Keyword = null,
    IReadOnlyList<int>? CategoryIds = null,
    JobType? JobType = null,
    bool? Urgent = null,
    decimal? MinSalary = null,
    decimal? MaxSalary = null,
    SalaryType? SalaryType = null,
    DateOnly? WorkDate = null,
    TimeSpan? StartTime = null,
    TimeSpan? EndTime = null,
    string? ProvinceCode = null,
    string? ProvinceName = null,
    string? WardCode = null,
    string? DistrictName = null,
    string? LegacyDistrictCode = null,
    string? LegacyDistrictName = null);

public sealed record SearchJobDiscoveryRequest(
    JobDiscoveryGeoMode GeoMode = JobDiscoveryGeoMode.AdminArea,
    ViewportBoundsDto? Viewport = null,
    RadiusCenterDto? RadiusCenter = null,
    JobDiscoveryFilterDto? Filters = null,
    double? Zoom = null,
    bool ForceGridMode = false,
    int? MaxPointLocations = null,
    string? SortBy = "createdAt",
    string? SortOrder = "desc",
    int Page = 1,
    int PageSize = 10,
    bool IncludeMapFeatures = true);

public sealed record AppliedDiscoveryScopeDto(
    JobDiscoveryGeoMode GeoMode,
    string ScopeLabel,
    ViewportBoundsDto? Viewport = null,
    string? ProvinceCode = null,
    string? ProvinceName = null,
    string? WardCode = null,
    string? DistrictName = null,
    RadiusCenterDto? RadiusCenter = null,
    string? LegacyDistrictCode = null,
    string? LegacyDistrictName = null);

public sealed record JobDiscoveryTotalsDto(
    int LocationCount,
    int JobCount,
    int OpenShiftCount,
    int OpenVacancies,
    int RemoteJobCount);

public sealed record MapPinJobPreviewDto(
    long JobId,
    string Title,
    string CompanyName,
    JobType JobType,
    bool Urgent,
    bool IsCompanyVerified,
    decimal? SalaryAmount,
    SalaryType SalaryType,
    string SalaryDisplay,
    int OpenShiftCount,
    int OpenVacancies);

public sealed record MapLocationPinDto(
    string LocationKey,
    double Latitude,
    double Longitude,
    string Label,
    string Address,
    int JobCount,
    int OpenShiftCount,
    int OpenVacancies,
    decimal? MinHourly,
    string PrimarySalaryDisplay,
    JobType PrimaryJobType,
    bool HasUrgent,
    bool VerifiedAny,
    IReadOnlyList<MapPinJobPreviewDto> PreviewJobs,
    double? DistanceKm = null,
    JobLocationSource PrimaryLocationSource = JobLocationSource.LegacyUnverified,
    bool HasVerifiedPin = false,
    string? WardCode = null,
    string? LegacyDistrictCode = null);

public sealed record MapGridCellDto(
    string CellKey,
    double Latitude,
    double Longitude,
    double MinLat,
    double MinLng,
    double MaxLat,
    double MaxLng,
    int JobCount,
    int LocationCount,
    int OpenShiftCount,
    int OpenVacancies,
    decimal? MinHourly,
    string PrimarySalaryDisplay,
    bool HasUrgent);

public sealed record SearchJobDiscoveryResponse(
    string Mode,
    DateTime EvaluatedAtUtc,
    AppliedDiscoveryScopeDto AppliedScope,
    JobDiscoveryTotalsDto Totals,
    IReadOnlyList<MapLocationPinDto>? Locations,
    PaginatedResult<JobSummaryDto> ListPage,
    IReadOnlyList<MapGridCellDto>? Grid = null);

public sealed record GetLocationJobsRequest(
    string LocationKey,
    JobDiscoveryGeoMode GeoMode = JobDiscoveryGeoMode.AdminArea,
    ViewportBoundsDto? Viewport = null,
    RadiusCenterDto? RadiusCenter = null,
    JobDiscoveryFilterDto? Filters = null,
    string? SortBy = "createdAt",
    string? SortOrder = "desc");

public sealed record GetLocationJobsResponse(
    string LocationKey,
    double Latitude,
    double Longitude,
    int JobCount,
    int OpenShiftCount,
    int OpenVacancies,
    IReadOnlyList<JobSummaryDto> Items);

public sealed record GetAreaCountsQuery(
    string? ProvinceCode = "01",
    string Level = "ward",
    JobDiscoveryFilterDto? Filters = null);

public sealed record AreaCountItemDto(
    string Code,
    string Name,
    string ProvinceCode,
    string? SecondaryHint,
    double Latitude,
    double Longitude,
    int JobCount,
    int OpenShiftCount,
    int OpenVacancies);

public sealed record GetAreaCountsResponse(
    string Level,
    string? ProvinceCode,
    DateTime EvaluatedAtUtc,
    IReadOnlyList<AreaCountItemDto> Items);

public sealed record GetReferenceAreasQuery(
    string? ProvinceCode = null,
    string? Keyword = null);

public sealed record CampusReferenceDto(
    int Id,
    string Code,
    string UniversityName,
    string CampusName,
    string ShortLabel,
    string Address,
    string ProvinceCode,
    string? WardCode,
    string? LegacyDistrictCode,
    double Latitude,
    double Longitude);

public sealed record WardReferenceDto(
    string Code,
    string Name,
    string ProvinceCode,
    IReadOnlyList<string> LegacyDistrictNames);

public sealed record LegacyDistrictReferenceDto(
    string Code,
    string Name,
    string ProvinceCode,
    int MappedWardCount,
    IReadOnlyList<string> MappedWardNames);

public sealed record GetReferenceAreasResponse(
    IReadOnlyList<CampusReferenceDto> Campuses,
    IReadOnlyList<WardReferenceDto> Wards,
    IReadOnlyList<LegacyDistrictReferenceDto> LegacyDistricts);
