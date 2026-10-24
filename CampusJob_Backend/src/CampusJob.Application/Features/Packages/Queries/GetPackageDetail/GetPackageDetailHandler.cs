using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Packages.DTOs;

namespace CampusJob.Application.Features.Packages.Queries.GetPackageDetail;

public class GetPackageDetailHandler
{
    private readonly IPackageRepository _packageRepository;

    public GetPackageDetailHandler(IPackageRepository packageRepository)
    {
        _packageRepository = packageRepository;
    }

    public async Task<Result<PackageDto>> HandleAsync(GetPackageDetailQuery query, CancellationToken cancellationToken = default)
    {
        var p = await _packageRepository.GetByIdAsync(query.PackageId, cancellationToken);
        if (p is null)
            return Result<PackageDto>.Failure($"Package {query.PackageId} not found.");

        return Result<PackageDto>.Success(new PackageDto(
            p.Id, p.Name, p.Price, p.NormalPostLimit, p.UrgentPostLimit, p.DurationDays));
    }
}
