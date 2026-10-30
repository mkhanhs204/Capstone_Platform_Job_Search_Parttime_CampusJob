using CampusJob.Application.Features.Packages.DTOs;
using CampusJob.Application.Features.Packages.Queries.GetPackageDetail;
using CampusJob.Application.Features.Packages.Queries.GetPackages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PackagesController : ControllerBase
{
    private readonly GetPackagesHandler _getPackagesHandler;
    private readonly GetPackageDetailHandler _getPackageDetailHandler;

    public PackagesController(
        GetPackagesHandler getPackagesHandler,
        GetPackageDetailHandler getPackageDetailHandler)
    {
        _getPackagesHandler = getPackagesHandler;
        _getPackageDetailHandler = getPackageDetailHandler;
    }

    /// <summary>View Job Posting Packages – danh sách gói đăng tin đang mở bán (UC-58).</summary>
    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PackageDto>>> GetPackages(CancellationToken cancellationToken)
    {
        var result = await _getPackagesHandler.HandleAsync(new GetPackagesQuery(), cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Chi tiết một gói đăng tin đang mở bán.</summary>
    [AllowAnonymous]
    [HttpGet("{id:long}")]
    public async Task<ActionResult<PackageDto>> GetPackageDetail(long id, CancellationToken cancellationToken)
    {
        var result = await _getPackageDetailHandler.HandleAsync(new GetPackageDetailQuery(id), cancellationToken);
        return Ok(result.Value);
    }
}
