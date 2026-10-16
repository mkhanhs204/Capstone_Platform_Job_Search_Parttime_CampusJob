using CampusJob.Application.Features.Packages.Commands.PurchasePackage;
using CampusJob.Application.Features.Packages.DTOs;
using CampusJob.Application.Features.Packages.Queries.GetPackageDetail;
using CampusJob.Application.Features.Packages.Queries.GetPackagePurchaseDetail;
using CampusJob.Application.Features.Packages.Queries.GetPackages;
using CampusJob.Application.Features.Packages.Queries.GetRecruiterPurchases;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

public record PurchasePackageRequest(string RecruiterId, string? ReturnUrl = null, string? CancelUrl = null);

[ApiController]
[Route("api/[controller]")]
public class PackagesController : ControllerBase
{
    private readonly GetPackagesHandler _getPackagesHandler;
    private readonly GetPackageDetailHandler _getPackageDetailHandler;
    private readonly PurchasePackageHandler _purchasePackageHandler;
    private readonly GetPackagePurchaseDetailHandler _getPurchaseDetailHandler;
    private readonly GetRecruiterPurchasesHandler _getRecruiterPurchasesHandler;

    public PackagesController(
        GetPackagesHandler getPackagesHandler,
        GetPackageDetailHandler getPackageDetailHandler,
        PurchasePackageHandler purchasePackageHandler,
        GetPackagePurchaseDetailHandler getPurchaseDetailHandler,
        GetRecruiterPurchasesHandler getRecruiterPurchasesHandler)
    {
        _getPackagesHandler = getPackagesHandler;
        _getPackageDetailHandler = getPackageDetailHandler;
        _purchasePackageHandler = purchasePackageHandler;
        _getPurchaseDetailHandler = getPurchaseDetailHandler;
        _getRecruiterPurchasesHandler = getRecruiterPurchasesHandler;
    }

    /// <summary>View Job Posting Packages – danh sách gói đăng tin đang mở bán (UC-58).</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PackageDto>>> GetPackages(CancellationToken cancellationToken)
    {
        var result = await _getPackagesHandler.HandleAsync(new GetPackagesQuery(), cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Chi tiết một gói đăng tin.</summary>
    [HttpGet("{id:long}")]
    public async Task<ActionResult<PackageDto>> GetPackageDetail(long id, CancellationToken cancellationToken)
    {
        var result = await _getPackageDetailHandler.HandleAsync(new GetPackageDetailQuery(id), cancellationToken);
        if (result.IsFailure)
            return NotFound(new { Message = result.Error });
        return Ok(result.Value);
    }

    /// <summary>Purchase Job Posting Package – Mua gói đăng tin (UC-59).</summary>
    [HttpPost("purchase")]
    public async Task<ActionResult<PurchasePackageResponseDto>> PurchasePackage(
        [FromBody] PurchasePackageCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _purchasePackageHandler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { Message = result.Error });

        return Ok(result.Value);
    }

    /// <summary>Purchase Job Posting Package theo ID – Mua gói đăng tin theo package id (UC-59).</summary>
    [HttpPost("{id:long}/purchase")]
    public async Task<ActionResult<PurchasePackageResponseDto>> PurchasePackageById(
        long id,
        [FromBody] PurchasePackageRequest request,
        CancellationToken cancellationToken)
    {
        var command = new PurchasePackageCommand(request.RecruiterId, id, request.ReturnUrl, request.CancelUrl);
        var result = await _purchasePackageHandler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { Message = result.Error });

        return Ok(result.Value);
    }

    /// <summary>Xem chi tiết giao dịch mua gói theo ID giao dịch.</summary>
    [HttpGet("purchases/{id:long}")]
    public async Task<ActionResult<PackagePurchaseDetailDto>> GetPurchaseDetail(
        long id,
        CancellationToken cancellationToken)
    {
        var result = await _getPurchaseDetailHandler.HandleAsync(new GetPackagePurchaseDetailQuery(id), cancellationToken);
        if (result.IsFailure)
            return NotFound(new { Message = result.Error });

        return Ok(result.Value);
    }

    /// <summary>Xem lịch sử giao dịch mua gói của Nhà tuyển dụng (UC-63).</summary>
    [HttpGet("purchases/recruiter/{recruiterId}")]
    public async Task<ActionResult<IReadOnlyList<PackagePurchaseDetailDto>>> GetRecruiterPurchases(
        string recruiterId,
        CancellationToken cancellationToken)
    {
        var result = await _getRecruiterPurchasesHandler.HandleAsync(new GetRecruiterPurchasesQuery(recruiterId), cancellationToken);
        return Ok(result.Value);
    }
}
