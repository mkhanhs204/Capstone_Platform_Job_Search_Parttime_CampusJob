using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.Persistence;

public sealed record ResolvedJobAdminArea(
    string? ProvinceCode,
    string? WardCode,
    string? LegacyDistrictCode,
    JobAreaResolutionSource ResolvedBy);

public interface IAdminAreaResolver
{
    Task<ResolvedJobAdminArea> ResolveJobAreaAsync(
        double latitude,
        double longitude,
        string? address,
        string? oldFormattedAddress = null,
        CancellationToken cancellationToken = default);
}
