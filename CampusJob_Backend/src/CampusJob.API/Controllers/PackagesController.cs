using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Features.Packages.Commands.PurchasePackage;
using CampusJob.Application.Features.Packages.DTOs;
using CampusJob.Application.Features.Packages.Queries.GetPackageDetail;
using CampusJob.Application.Features.Packages.Queries.GetPackagePurchaseDetail;
using CampusJob.Application.Features.Packages.Queries.GetPackages;
using CampusJob.Application.Features.Packages.Queries.GetRecruiterPurchases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

public record PurchasePackageRequest(string? RecruiterId = null, string? ReturnUrl = null, string? CancelUrl = null);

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
        if (result.IsFailure)
            return NotFound(new { Message = result.Error });
        return Ok(result.Value);
    }

    /// <summary>Purchase Job Posting Package – Mua gói đăng tin (UC-59).</summary>
    [Authorize(Roles = "RECRUITER")]
    [HttpPost("purchase")]
    public async Task<ActionResult<PurchasePackageResponseDto>> PurchasePackage(
        [FromBody] PurchasePackageCommand command,
        CancellationToken cancellationToken)
    {
        var recruiterId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(recruiterId))
            return Unauthorized();

        // Luôn sử dụng UserId từ JWT làm RecruiterId để đảm bảo an toàn
        command = command with { RecruiterId = recruiterId };

        var result = await _purchasePackageHandler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { Message = result.Error });

        return Ok(result.Value);
    }

    /// <summary>Purchase Job Posting Package theo ID – Mua gói đăng tin theo package id (UC-59).</summary>
    [Authorize(Roles = "RECRUITER")]
    [HttpPost("{id:long}/purchase")]
    public async Task<ActionResult<PurchasePackageResponseDto>> PurchasePackageById(
        long id,
        [FromBody] PurchasePackageRequest request,
        CancellationToken cancellationToken)
    {
        var recruiterId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(recruiterId))
            return Unauthorized();

        var command = new PurchasePackageCommand(recruiterId, id, request.ReturnUrl, request.CancelUrl);
        var result = await _purchasePackageHandler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { Message = result.Error });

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
        if (result.IsFailure)
            return NotFound(new { Message = result.Error });

        // Nếu là Recruiter, chỉ được xem giao dịch mua của chính mình
        if (User.IsInRole("RECRUITER") && result.Value.RecruiterId != _currentUser.UserId)
            return Forbid();

        return Ok(result.Value);
    }

    /// <summary>Xem lịch sử giao dịch mua gói của Nhà tuyển dụng (UC-63).</summary>
    [Authorize(Roles = "RECRUITER,MANAGER,ADMIN")]
    [HttpGet("purchases/my-history")]
    [HttpGet("purchases/recruiter/{recruiterId}")]
    public async Task<ActionResult<IReadOnlyList<PackagePurchaseDetailDto>>> GetRecruiterPurchases(
        string? recruiterId,
        CancellationToken cancellationToken)
    {
        var currentUserId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(currentUserId))
            return Unauthorized();

        var targetRecruiterId = string.IsNullOrWhiteSpace(recruiterId) || recruiterId == "me" || User.IsInRole("RECRUITER")
            ? currentUserId
            : recruiterId;

        // Nếu là Recruiter và cố tình truyền ID người khác, chặn lại
        if (User.IsInRole("RECRUITER") && !string.IsNullOrWhiteSpace(recruiterId) && recruiterId != "me" && recruiterId != currentUserId)
            return Forbid();

        var result = await _getRecruiterPurchasesHandler.HandleAsync(new GetRecruiterPurchasesQuery(targetRecruiterId), cancellationToken);
        return Ok(result.Value);
    }
}
