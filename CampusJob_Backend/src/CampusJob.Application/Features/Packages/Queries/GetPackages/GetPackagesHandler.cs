using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Packages.DTOs;

namespace CampusJob.Application.Features.Packages.Queries.GetPackages;

public class GetPackagesHandler
{
    private readonly IPackageRepository _packageRepository;

    public GetPackagesHandler(IPackageRepository packageRepository)
    {
        _packageRepository = packageRepository;
    }

    public async Task<Result<IReadOnlyList<PackageDto>>> HandleAsync(GetPackagesQuery query, CancellationToken cancellationToken = default)
    {
        var packages = await _packageRepository.GetActivePackagesAsync(cancellationToken);

        var dtos = packages.Select(p => new PackageDto(
            p.Id, p.Name, p.Price, p.NormalPostLimit, p.UrgentPostLimit, p.DurationDays
        )).ToList();

        return Result<IReadOnlyList<PackageDto>>.Success(dtos);
    }
}
