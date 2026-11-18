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
using CampusJob.Application.Features.Recruiters.Verification.Commands.SubmitRecruiterVerification;
using CampusJob.Application.Features.Recruiters.Verification.Queries.GetMyRecruiterVerification;
using CampusJob.Application.Features.Recruiters.Verification.Queries.GetRecruiterVerificationDocumentAccess;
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
    public string? QrRawPayload { get; set; }
}

public class SubmitRecruiterVerificationFormRequest
{
    public string EmployerType { get; set; } = string.Empty;
    public bool AgreePrivacyPolicy { get; set; }
    public string ContactPersonName { get; set; } = string.Empty;
    public string ContactPersonRole { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;
    public string ContactEmail { get; set; } = string.Empty;
    public string WorkplaceAddress { get; set; } = string.Empty;
    // Group 1: INDIVIDUAL
    public string? RelationToJob { get; set; }
    public string? RecruitmentPurpose { get; set; }
    public string? SocialProfileUrl { get; set; }
    public string? BackupContactPhone { get; set; }
    public string? DeclaredCitizenId { get; set; }
    // Group 2: HOUSEHOLD_STORE
    public string? StoreName { get; set; }
    public string? OwnerOrManagerName { get; set; }
    public string? HouseholdTaxCode { get; set; }
    public string? StorefrontPublicUrl { get; set; }
    // Group 3: ENTERPRISE
    public string? LegalCompanyName { get; set; }
    public string? BrandName { get; set; }
    public string? EnterpriseTaxCode { get; set; }
    public string? RegisteredHeadquartersAddress { get; set; }
    public string? BranchAddress { get; set; }
    public string? LegalRepresentativeName { get; set; }
    public string? CompanyWebsiteUrl { get; set; }
    // Proof files
    public List<IFormFile>? Documents { get; set; }
    public List<string>? DocumentTypes { get; set; }
}

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "RECRUITER")]
public class RecruitersController : ControllerBase
{
    private readonly GetRecruiterQuotaHandler _getRecruiterQuotaHandler;
    private readonly GetRecruiterQuotaHistoryHandler _getRecruiterQuotaHistoryHandler;
    private readonly DeductPostingQuotaHandler _deductPostingQuotaHandler;
    private readonly ICurrentUser _currentUser;
    private readonly GetMyRecruiterProfileHandler _getMyRecruiterProfileHandler;
    private readonly UpdateMyRecruiterProfileHandler _updateMyRecruiterProfileHandler;
    private readonly VerifyRecruiterEkycHandler _verifyRecruiterEkycHandler;
    private readonly SubmitRecruiterVerificationHandler _submitVerificationHandler;
    private readonly GetMyRecruiterVerificationHandler _getMyVerificationHandler;
    private readonly GetRecruiterVerificationDocumentAccessHandler _getVerificationDocAccessHandler;

    public RecruitersController(
        GetRecruiterQuotaHandler getRecruiterQuotaHandler,
        GetRecruiterQuotaHistoryHandler getRecruiterQuotaHistoryHandler,
        GetTransactionHistoryHandler getTransactionHistoryHandler,
        DeductPostingQuotaHandler deductPostingQuotaHandler,
        ICurrentUser currentUser,
        GetMyRecruiterProfileHandler getMyRecruiterProfileHandler = null!,
        UpdateMyRecruiterProfileHandler updateMyRecruiterProfileHandler = null!,
        VerifyRecruiterEkycHandler verifyRecruiterEkycHandler = null!,
        SubmitRecruiterVerificationHandler submitVerificationHandler = null!,
        GetMyRecruiterVerificationHandler getMyVerificationHandler = null!,
        GetRecruiterVerificationDocumentAccessHandler getVerificationDocAccessHandler = null!)
    {
        _getRecruiterQuotaHandler = getRecruiterQuotaHandler;
        _getRecruiterQuotaHistoryHandler = getRecruiterQuotaHistoryHandler;
        _deductPostingQuotaHandler = deductPostingQuotaHandler;
        _currentUser = currentUser;
        _getMyRecruiterProfileHandler = getMyRecruiterProfileHandler;
        _updateMyRecruiterProfileHandler = updateMyRecruiterProfileHandler;
        _verifyRecruiterEkycHandler = verifyRecruiterEkycHandler;
        _submitVerificationHandler = submitVerificationHandler;
        _getMyVerificationHandler = getMyVerificationHandler;
        _getVerificationDocAccessHandler = getVerificationDocAccessHandler;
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
        await using var cardStream = request.CardImage?.Length > 0 ? request.CardImage.OpenReadStream() : null;
        await using var selfieStream = request.SelfieImage?.Length > 0 ? request.SelfieImage.OpenReadStream() : null;

        var command = new VerifyRecruiterEkycCommand(
            CardImageStream: cardStream,
            CardImageFileName: request.CardImage?.FileName,
            SelfieImageStream: selfieStream,
            SelfieImageFileName: request.SelfieImage?.FileName,
            AgreePrivacyPolicy: request.AgreePrivacyPolicy,
            DeclaredIdNumber: request.DeclaredIdNumber,
            DeclaredFullName: request.DeclaredFullName,
            DeclaredDateOfBirth: request.DeclaredDateOfBirth,
            DeclaredGender: request.DeclaredGender,
            DeclaredExpiryDate: request.DeclaredExpiryDate,
            QrRawPayload: request.QrRawPayload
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
    public async Task<ActionResult<RecruiterQuotaDto>> GetQuota(CancellationToken cancellationToken)
    {
        var result = await _getRecruiterQuotaHandler.HandleAsync(new GetRecruiterQuotaQuery(), cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Xem lịch sử biến động hạn mức đăng tin (Credit History / Sổ cái) của NTD (UC-62).</summary>
    [HttpGet("me/quota/history")]
    public async Task<ActionResult<PaginatedResult<RecruiterQuotaLedgerDto>>> GetQuotaHistory(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await _getRecruiterQuotaHistoryHandler.HandleAsync(
            new GetRecruiterQuotaHistoryQuery(pageNumber, pageSize),
            cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Khấu trừ hạn mức đăng tin khi đăng bài tuyển dụng (BR-02, BR-03).</summary>
    [HttpPost("me/quota/deduct")]
    public async Task<IActionResult> DeductQuota(
        [FromBody] DeductPostingQuotaCommand command,
        CancellationToken cancellationToken)
    {
        await _deductPostingQuotaHandler.HandleAsync(command, cancellationToken);
        return Ok(new { Success = true, Message = "Quota deducted and ledger recorded successfully." });
    }

    /// <summary>Xem trạng thái xác minh uy tín và lịch sử hồ sơ đã gửi của Nhà tuyển dụng hiện tại.</summary>
    [HttpGet("me/verification")]
    public async Task<ActionResult<RecruiterVerificationSummaryDto>> GetMyVerification(CancellationToken cancellationToken)
    {
        var result = await _getMyVerificationHandler.HandleAsync(new GetMyRecruiterVerificationQuery(), cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Gửi hồ sơ xác minh Nhà tuyển dụng theo loại hình (Cá nhân, Cửa hàng/HKD, Doanh nghiệp) để Manager duyệt.</summary>
    [HttpPost("me/verification")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(30 * 1024 * 1024)]
    public async Task<ActionResult<RecruiterVerificationRequestDto>> SubmitMyVerification(
        [FromForm] SubmitRecruiterVerificationFormRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryParseEmployerType(request.EmployerType, out var employerType))
            return BadRequest(new { Message = "Loại hình nhà tuyển dụng không hợp lệ. Chỉ hỗ trợ INDIVIDUAL, HOUSEHOLD_STORE hoặc ENTERPRISE." });

        var openStreams = new List<Stream>();
        try
        {
            var docInputs = new List<VerificationUploadFileInput>();
            var files = request.Documents ?? [];
            for (var i = 0; i < files.Count; i++)
            {
                var file = files[i];
                var stream = file.OpenReadStream();
                openStreams.Add(stream);
                var docTypeRaw = request.DocumentTypes is not null && i < request.DocumentTypes.Count
                    ? request.DocumentTypes[i]
                    : null;
                docInputs.Add(new VerificationUploadFileInput(
                    stream,
                    file.FileName,
                    file.ContentType,
                    file.Length,
                    ParseDocumentType(docTypeRaw)));
            }

            var command = new SubmitRecruiterVerificationCommand(
                EmployerType: employerType,
                AgreePrivacyPolicy: request.AgreePrivacyPolicy,
                ContactPersonName: request.ContactPersonName,
                ContactPersonRole: request.ContactPersonRole,
                ContactPhone: request.ContactPhone,
                ContactEmail: request.ContactEmail,
                WorkplaceAddress: request.WorkplaceAddress,
                RelationToJob: request.RelationToJob,
                RecruitmentPurpose: request.RecruitmentPurpose,
                SocialProfileUrl: request.SocialProfileUrl,
                BackupContactPhone: request.BackupContactPhone,
                DeclaredCitizenId: request.DeclaredCitizenId,
                StoreName: request.StoreName,
                OwnerOrManagerName: request.OwnerOrManagerName,
                HouseholdTaxCode: request.HouseholdTaxCode,
                StorefrontPublicUrl: request.StorefrontPublicUrl,
                LegalCompanyName: request.LegalCompanyName,
                BrandName: request.BrandName,
                EnterpriseTaxCode: request.EnterpriseTaxCode,
                RegisteredHeadquartersAddress: request.RegisteredHeadquartersAddress,
                BranchAddress: request.BranchAddress,
                LegalRepresentativeName: request.LegalRepresentativeName,
                CompanyWebsiteUrl: request.CompanyWebsiteUrl,
                Documents: docInputs);

            var result = await _submitVerificationHandler.HandleAsync(command, cancellationToken);
            return Ok(result.Value);
        }
        finally
        {
            foreach (var s in openStreams)
                await s.DisposeAsync();
        }
    }

    /// <summary>Lấy URL ký tạm thời để Nhà tuyển dụng xem lại tài liệu minh chứng đã nộp.</summary>
    [HttpGet("me/verification/documents/{documentId:long}/access")]
    public async Task<IActionResult> GetMyVerificationDocumentAccess(
        long documentId,
        [FromQuery] bool download = false,
        CancellationToken cancellationToken = default)
    {
        var result = await _getVerificationDocAccessHandler.HandleAsync(
            new GetRecruiterVerificationDocumentAccessQuery(documentId, download),
            isManagerOrAdmin: false,
            cancellationToken);
        return Ok(result.Value);
    }

    private static bool TryParseEmployerType(string? raw, out RecruiterEmployerType type)
    {
        switch ((raw ?? string.Empty).Trim().ToUpperInvariant())
        {
            case "INDIVIDUAL":
                type = RecruiterEmployerType.Individual;
                return true;
            case "HOUSEHOLD_STORE":
            case "STORE":
                type = RecruiterEmployerType.HouseholdStore;
                return true;
            case "ENTERPRISE":
                type = RecruiterEmployerType.Enterprise;
                return true;
            default:
                type = default;
                return false;
        }
    }

    private static RecruiterVerificationDocumentType ParseDocumentType(string? raw) =>
        (raw ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "BUSINESS_LICENSE" => RecruiterVerificationDocumentType.BusinessLicense,
            "STOREFRONT_PHOTO" => RecruiterVerificationDocumentType.StorefrontPhoto,
            "AUTHORIZATION_LETTER" => RecruiterVerificationDocumentType.AuthorizationLetter,
            "REPRESENTATIVE_ID_CARD" => RecruiterVerificationDocumentType.RepresentativeIdCard,
            _ => RecruiterVerificationDocumentType.OtherProof
        };
}
