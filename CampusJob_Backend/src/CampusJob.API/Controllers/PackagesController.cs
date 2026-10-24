using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Packages.Commands.PurchasePackage;
using CampusJob.Application.Features.Packages.DTOs;
using CampusJob.Application.Features.Packages.Queries.GetPackageDetail;
using CampusJob.Application.Features.Packages.Queries.GetPackagePurchaseDetail;
using CampusJob.Application.Features.Packages.Queries.GetPackages;
using CampusJob.Application.Features.Packages.Queries.GetRecruiterPurchases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PackagesController : ControllerBase
{
    private readonly GetPackagesHandler _getPackagesHandler;
    private readonly GetPackageDetailHandler _getPackageDetailHandler;
    private readonly PurchasePackageHandler _purchasePackageHandler;
    private readonly GetPackagePurchaseDetailHandler _getPurchaseDetailHandler;
    private readonly GetRecruiterPurchasesHandler _getRecruiterPurchasesHandler;
    private readonly ICurrentUser _currentUser;

    public PackagesController(
        GetPackagesHandler getPackagesHandler,
        GetPackageDetailHandler getPackageDetailHandler,
        PurchasePackageHandler purchasePackageHandler,
        GetPackagePurchaseDetailHandler getPurchaseDetailHandler,
        GetRecruiterPurchasesHandler getRecruiterPurchasesHandler,
        ICurrentUser currentUser)
    {
        _getPackagesHandler = getPackagesHandler;
        _getPackageDetailHandler = getPackageDetailHandler;
        _purchasePackageHandler = purchasePackageHandler;
        _getPurchaseDetailHandler = getPurchaseDetailHandler;
        _getRecruiterPurchasesHandler = getRecruiterPurchasesHandler;
        _currentUser = currentUser;
    }

    /// <summary>View Job Posting Packages – danh sách gói đăng tin đang mở bán (UC-58).</summary>
    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PackageDto>>> GetPackages(CancellationToken cancellationToken)
    {
        var result = await _getPackagesHandler.HandleAsync(new GetPackagesQuery(), cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Chi tiết một gói đăng tin.</summary>
    [AllowAnonymous]
    [HttpGet("{id:long}")]
    public async Task<ActionResult<PackageDto>> GetPackageDetail(long id, CancellationToken cancellationToken)
    {
        var result = await _getPackageDetailHandler.HandleAsync(new GetPackageDetailQuery(id), cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Purchase Job Posting Package – Mua gói đăng tin (UC-59).</summary>
    [Authorize(Roles = "RECRUITER")]
    [HttpPost("purchase")]
    public async Task<ActionResult<PurchasePackageResponseDto>> PurchasePackage(
        [FromBody] PurchasePackageCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _purchasePackageHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Purchase Job Posting Package theo ID – Mua gói đăng tin theo package id (UC-59).</summary>
    [Authorize(Roles = "RECRUITER")]
    [HttpPost("{id:long}/purchase")]
    public async Task<ActionResult<PurchasePackageResponseDto>> PurchasePackageById(
        long id,
        [FromBody] PurchasePackageCommand? command,
        CancellationToken cancellationToken)
    {
        var cmd = (command ?? new PurchasePackageCommand()) with { PackageId = id };
        var result = await _purchasePackageHandler.HandleAsync(cmd, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Xem chi tiết giao dịch mua gói theo ID giao dịch.</summary>
    [Authorize(Roles = "RECRUITER,MANAGER,ADMIN")]
    [HttpGet("purchases/{id:long}")]
    public async Task<ActionResult<PackagePurchaseDetailDto>> GetPurchaseDetail(
        long id,
        CancellationToken cancellationToken)
    {
        var result = await _getPurchaseDetailHandler.HandleAsync(new GetPackagePurchaseDetailQuery(id), cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Xem lịch sử giao dịch mua gói của Nhà tuyển dụng (UC-63).</summary>
    [Authorize(Roles = "RECRUITER,MANAGER,ADMIN")]
    [HttpGet("purchases/my-history")]
    [HttpGet("purchases/recruiter/{recruiterId}")]
    public async Task<ActionResult<PaginatedResult<PackagePurchaseDetailDto>>> GetRecruiterPurchases(
        string? recruiterId,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        if (User.IsInRole("RECRUITER") && !string.IsNullOrWhiteSpace(recruiterId) && recruiterId != "me" && recruiterId != _currentUser.UserId)
            return Forbid();

        var result = await _getRecruiterPurchasesHandler.HandleAsync(
            new GetRecruiterPurchasesQuery(pageNumber, pageSize),
            cancellationToken);
        return Ok(result.Value);
    }
}
