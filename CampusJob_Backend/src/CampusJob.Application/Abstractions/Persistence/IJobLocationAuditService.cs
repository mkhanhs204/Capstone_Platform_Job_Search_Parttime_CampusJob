using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.Persistence;

public sealed record JobLocationAuditItemDto(
    long JobId,
    string Title,
    string Address,
    double Latitude,
    double Longitude,
    bool IsRemote,
    JobLocationSource CurrentLocationSource,
    JobLocationSource ProposedLocationSource,
    string? ProposedProvinceCode,
    string? ProposedWardCode,
    string? ProposedLegacyDistrictCode,
    JobAreaResolutionSource ProposedAreaResolvedBy,
    string AuditNote);

public sealed record JobLocationAuditReportDto(
    bool DryRun,
    int TotalJobsScanned,
    int PreservedConfirmedPinCount,
    int PreservedGeocodedCount,
    int ClassifiedLegacyUnverifiedCount,
    int ClassifiedFallbackCount,
    int AreaResolvedCount,
    int AreaUnresolvedCount,
    int UpdatedRowCount,
    IReadOnlyList<JobLocationAuditItemDto> Items);

public interface IJobLocationAuditService
{
    Task<JobLocationAuditReportDto> AuditAndClassifyAsync(
        bool applyChanges = false,
        CancellationToken cancellationToken = default);
}
