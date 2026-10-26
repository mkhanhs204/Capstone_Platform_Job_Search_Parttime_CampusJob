using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Payments.Commands.DeductPostingQuota;
using CampusJob.Application.Features.Payments.DTOs;
using CampusJob.Application.Features.Payments.Queries.GetRecruiterQuota;
using CampusJob.Application.Features.Payments.Queries.GetRecruiterQuotaHistory;
using CampusJob.Application.Features.Payments.Queries.GetTransactionHistory;
using CampusJob.Application.Features.Recruiters.Commands.UpdateMyRecruiterProfile;
using CampusJob.Application.Features.Recruiters.Commands.VerifyRecruiterEkyc;
using CampusJob.Application.Features.Recruiters.DTOs;
using CampusJob.Application.Features.Recruiters.Queries.GetMyRecruiterProfile;
using CampusJob.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

public record DeductQuotaRequest(long JobId, bool IsUrgent = false);

public record UpdateRecruiterProfileRequest(
    string CompanyName,
    string? CompanyAddress,
    string? Description,
    string? WebsiteUrl,
    string? LogoUrl = null
);

public class VerifyRecruiterEkycFormRequest
{
    public IFormFile? CardImage { get; set; }
    public IFormFile? SelfieImage { get; set; }
    public bool AgreePrivacyPolicy { get; set; }
    public string? DeclaredIdNumber { get; set; }
    public string? DeclaredFullName { get; set; }
    public string? DeclaredDateOfBirth { get; set; }
    public string? DeclaredGender { get; set; }
    public string? DeclaredExpiryDate { get; set; }
}

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "RECRUITER")]
public class RecruitersController : ControllerBase
{
    private readonly GetRecruiterQuotaHandler _getRecruiterQuotaHandler;
    private readonly GetRecruiterQuotaHistoryHandler _getRecruiterQuotaHistoryHandler;
    private readonly GetTransactionHistoryHandler _getTransactionHistoryHandler;
    private readonly DeductPostingQuotaHandler _deductPostingQuotaHandler;
    private readonly ICurrentUser _currentUser;
    private readonly GetMyRecruiterProfileHandler _getMyRecruiterProfileHandler;
    private readonly UpdateMyRecruiterProfileHandler _updateMyRecruiterProfileHandler;
    private readonly VerifyRecruiterEkycHandler _verifyRecruiterEkycHandler;

    public RecruitersController(
        GetRecruiterQuotaHandler getRecruiterQuotaHandler,
        GetRecruiterQuotaHistoryHandler getRecruiterQuotaHistoryHandler,
        GetTransactionHistoryHandler getTransactionHistoryHandler,
        DeductPostingQuotaHandler deductPostingQuotaHandler,
        ICurrentUser currentUser,
        GetMyRecruiterProfileHandler getMyRecruiterProfileHandler = null!,
        UpdateMyRecruiterProfileHandler updateMyRecruiterProfileHandler = null!,
        VerifyRecruiterEkycHandler verifyRecruiterEkycHandler = null!)
    {
        _getRecruiterQuotaHandler = getRecruiterQuotaHandler;
        _getRecruiterQuotaHistoryHandler = getRecruiterQuotaHistoryHandler;
        _getTransactionHistoryHandler = getTransactionHistoryHandler;
        _deductPostingQuotaHandler = deductPostingQuotaHandler;
        _currentUser = currentUser;
        _getMyRecruiterProfileHandler = getMyRecruiterProfileHandler;
        _updateMyRecruiterProfileHandler = updateMyRecruiterProfileHandler;
        _verifyRecruiterEkycHandler = verifyRecruiterEkycHandler;
    }

    /// <summary>Lấy thông tin hồ sơ công ty và trạng thái xác minh eKYC của Nhà tuyển dụng hiện tại.</summary>
    [Authorize]
    [HttpGet("me/profile")]
    public async Task<ActionResult<RecruiterProfileDto>> GetMyProfile(CancellationToken cancellationToken)
    {
        var result = await _getMyRecruiterProfileHandler.HandleAsync(new GetMyRecruiterProfileQuery(), cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { Message = result.Error });

        return Ok(result.Value);
    }

    /// <summary>Cập nhật thông tin hồ sơ công ty / cửa hàng của Nhà tuyển dụng hiện tại.</summary>
    [Authorize]
    [HttpPut("me/profile")]
    public async Task<ActionResult<RecruiterProfileDto>> UpdateMyProfile(
        [FromBody] UpdateRecruiterProfileRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateMyRecruiterProfileCommand(
            request.CompanyName,
            request.CompanyAddress,
            request.Description,
            request.WebsiteUrl,
            request.LogoUrl);

        var result = await _updateMyRecruiterProfileHandler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { Message = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Xác minh danh tính Nhà tuyển dụng qua CCCD + Selfie (eKYC).
    /// Tuân thủ Nghị định 13/2023/NĐ-CP & Luật Căn cước 2023:
    /// - Zero-Retention: xử lý ảnh trực tiếp trên RAM, không lưu trữ ảnh CCCD/Selfie.
    /// - Bảo mật 3 lớp: HMAC-SHA256 (chống tạo lại tài khoản sau khi bị khóa), Masking (001*****2345), AES-256-GCM.
    /// </summary>
    [Authorize]
    [HttpPost("me/ekyc")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<ActionResult<RecruiterEkycVerificationResultDto>> VerifyMyEkyc(
        [FromForm] VerifyRecruiterEkycFormRequest request,
        CancellationToken cancellationToken)
    {
        if (request.CardImage is null || request.CardImage.Length == 0)
            return BadRequest(new { Message = "Vui lòng tải lên ảnh mặt trước thẻ CCCD." });

        if (request.SelfieImage is null || request.SelfieImage.Length == 0)
            return BadRequest(new { Message = "Vui lòng chụp hoặc tải lên ảnh chân dung (Selfie) để đối chiếu khuôn mặt." });

        await using var cardStream = request.CardImage.OpenReadStream();
        await using var selfieStream = request.SelfieImage.OpenReadStream();

        var command = new VerifyRecruiterEkycCommand(
            CardImageStream: cardStream,
            CardImageFileName: request.CardImage.FileName,
            SelfieImageStream: selfieStream,
            SelfieImageFileName: request.SelfieImage.FileName,
            AgreePrivacyPolicy: request.AgreePrivacyPolicy,
            DeclaredIdNumber: request.DeclaredIdNumber,
            DeclaredFullName: request.DeclaredFullName,
            DeclaredDateOfBirth: request.DeclaredDateOfBirth,
            DeclaredGender: request.DeclaredGender,
            DeclaredExpiryDate: request.DeclaredExpiryDate
        );

        var result = await _verifyRecruiterEkycHandler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { Message = result.Error });

        return Ok(result.Value);
    }

    [AllowAnonymous]
    [HttpGet("{id}/profile")]
    public IActionResult GetProfile(string id)
    {
        return Ok(new { Id = id, Message = "Recruiter profile placeholder" });
    }

    /// <summary>View Remaining Posting Quota – xem số lượt đăng tin còn lại của NTD (UC-62).</summary>
    [HttpGet("me/quota")]
    [HttpGet("{id}/quota")]
    public async Task<ActionResult<RecruiterQuotaDto>> GetQuota(string? id, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(id) && id != "me" && id != _currentUser.UserId)
            return Forbid();

        var result = await _getRecruiterQuotaHandler.HandleAsync(new GetRecruiterQuotaQuery(), cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Xem lịch sử biến động hạn mức đăng tin (Credit History / Sổ cái) của NTD (UC-62).</summary>
    [HttpGet("me/quota/history")]
    [HttpGet("{id}/quota/history")]
    public async Task<ActionResult<PaginatedResult<RecruiterQuotaLedgerDto>>> GetQuotaHistory(
        string? id,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(id) && id != "me" && id != _currentUser.UserId)
            return Forbid();

        var result = await _getRecruiterQuotaHistoryHandler.HandleAsync(
            new GetRecruiterQuotaHistoryQuery(pageNumber, pageSize),
            cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>View Transaction History – xem lịch sử giao dịch mua gói và thanh toán của NTD (UC-63).</summary>
    [HttpGet("me/transactions")]
    [HttpGet("{id}/transactions")]
    public async Task<ActionResult<PaginatedResult<TransactionHistoryItemDto>>> GetTransactions(
        string? id,
        [FromQuery] PaymentStatus? status,
        [FromQuery] DateTime? fromDateUtc,
        [FromQuery] DateTime? toDateUtc,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(id) && id != "me" && id != _currentUser.UserId)
            return Forbid();

        var query = new GetTransactionHistoryQuery(status, fromDateUtc, toDateUtc, pageNumber, pageSize);
        var result = await _getTransactionHistoryHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Khấu trừ hạn mức đăng tin khi đăng bài tuyển dụng (BR-02, BR-03).</summary>
    [HttpPost("me/quota/deduct")]
    [HttpPost("{id}/quota/deduct")]
    public async Task<IActionResult> DeductQuota(
        string? id,
        [FromBody] DeductPostingQuotaCommand command,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(id) && id != "me" && id != _currentUser.UserId)
            return Forbid();

        await _deductPostingQuotaHandler.HandleAsync(command, cancellationToken);
        return Ok(new { Success = true, Message = "Quota deducted and ledger recorded successfully." });
    }
}
