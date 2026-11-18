using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Recruiters.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Features.Recruiters.Verification.Commands.SubmitRecruiterVerification;

public sealed class SubmitRecruiterVerificationHandler(
    IRecruiterRepository recruiterRepository,
    IRecruiterVerificationRepository verificationRepository,
    IUserRepository userRepository,
    IRecruiterVerificationDocumentStorage documentStorage,
    ICccdSecurityService cccdSecurityService,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IModerationNotificationService? notificationService = null,
    ILogger<SubmitRecruiterVerificationHandler>? logger = null)
{
    private const long MaxFileSizeBytes = 5 * 1024 * 1024;
    private const int MaxFileCount = 5;
    private readonly ILogger<SubmitRecruiterVerificationHandler> _logger =
        logger ?? NullLogger<SubmitRecruiterVerificationHandler>.Instance;

    public async Task<Result<RecruiterVerificationRequestDto>> HandleAsync(
        SubmitRecruiterVerificationCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var recruiter = await recruiterRepository.GetByIdWithUserAsync(userId, cancellationToken);
        if (recruiter is null)
        {
            var user = await userRepository.GetByIdWithRoleAsync(userId, cancellationToken)
                ?? throw new AppException(ErrorCode.AuthenticationRequired);

            recruiter = new Recruiter
            {
                Id = userId,
                CompanyName = string.IsNullOrWhiteSpace(user.FullName) ? user.Username : user.FullName,
                Location = new Point(105.8342, 21.0278) { SRID = 4326 },
                IsVerified = false,
                User = user
            };
            await recruiterRepository.AddAsync(recruiter, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        if (await verificationRepository.HasPendingRequestAsync(userId, cancellationToken))
            throw new AppException(ErrorCode.RecruiterVerificationAlreadyPending);

        var docsInput = command.Documents ?? Array.Empty<VerificationUploadFileInput>();
        ValidateCommand(command, recruiter, docsInput);

        // If INDIVIDUAL supplied a 12-digit CCCD directly in the form, check anti-ban-evasion uniqueness.
        string? normalizedCitizenId = null;
        string? citizenIdHash = null;
        if (command.EmployerType == RecruiterEmployerType.Individual && !string.IsNullOrWhiteSpace(command.DeclaredCitizenId))
        {
            normalizedCitizenId = Regex.Replace(command.DeclaredCitizenId.Trim(), @"\s+", "");
            citizenIdHash = cccdSecurityService.ComputeHash(normalizedCitizenId);
            if (await recruiterRepository.IsCitizenIdHashUsedByAnotherRecruiterAsync(citizenIdHash, userId, cancellationToken))
            {
                throw new ValidationException(
                    nameof(command.DeclaredCitizenId),
                    "Số CCCD này đã được sử dụng để xác minh cho một tài khoản Nhà tuyển dụng khác.");
            }
        }

        // Upload proof files outside DB transaction so locks are kept minimal.
        var uploadedDocs = new List<(VerificationUploadFileInput Input, string Format, string Reference)>();
        try
        {
            foreach (var doc in docsInput)
            {
                var format = ResolveFormat(doc.ContentType, doc.OriginalFileName);
                var reference = await documentStorage.UploadAsync(doc.Content, format, userId, cancellationToken);
                uploadedDocs.Add((doc, format, reference));
            }
        }
        catch
        {
            await CleanupUploadedAsync(uploadedDocs.Select(x => x.Reference), userId);
            throw;
        }

        var nowUtc = clock.UtcNow;
        var entity = BuildEntity(command, recruiter, userId, citizenIdHash, normalizedCitizenId, uploadedDocs, nowUtc);

        var commitAttempted = false;
        try
        {
            await unitOfWork.BeginTransactionAsync(cancellationToken);

            if (!string.IsNullOrEmpty(normalizedCitizenId) && !string.IsNullOrEmpty(citizenIdHash))
            {
                recruiter.CitizenIdHash = citizenIdHash;
                recruiter.CitizenIdMasked = cccdSecurityService.Mask(normalizedCitizenId);
                recruiter.CitizenIdEncrypted = cccdSecurityService.Encrypt(normalizedCitizenId);
                recruiter.VerifiedFullName = command.ContactPersonName.Trim();
                recruiter.PrivacyConsentAtUtc = nowUtc;
                entity.CitizenIdMaskedSnapshot = recruiter.CitizenIdMasked;
            }

            recruiter.EmployerType = command.EmployerType;
            if (!recruiter.IsVerified)
            {
                recruiter.VerificationStatus = RecruiterVerificationStatus.PendingReview;
            }

            await recruiterRepository.UpdateAsync(recruiter, cancellationToken);
            await verificationRepository.AddRequestAsync(entity, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            commitAttempted = true;
            await unitOfWork.CommitTransactionAsync(cancellationToken);
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var rolledBack = false;
            try
            {
                await unitOfWork.RollbackTransactionAsync(recovery.Token);
                rolledBack = true;
            }
            catch
            {
                _logger.LogWarning("Rollback failed during recruiter verification submission for {RecruiterId}.", userId);
            }

            if (rolledBack && !commitAttempted)
            {
                await CleanupUploadedAsync(uploadedDocs.Select(x => x.Reference), userId);
            }
            throw;
        }

        if (notificationService is not null)
        {
            var displayName = command.EmployerType switch
            {
                RecruiterEmployerType.Enterprise => command.LegalCompanyName?.Trim() ?? recruiter.CompanyName,
                RecruiterEmployerType.HouseholdStore => command.StoreName?.Trim() ?? recruiter.CompanyName,
                _ => command.ContactPersonName.Trim()
            };

            await notificationService.NotifyManagersRecruiterVerificationSubmittedAsync(
                entity.Id,
                userId,
                displayName,
                command.EmployerType,
                cancellationToken);
        }

        entity.Recruiter = recruiter;
        return Result<RecruiterVerificationRequestDto>.Success(RecruiterVerificationMapping.ToDto(entity));
    }

    private void ValidateCommand(
        SubmitRecruiterVerificationCommand command,
        Recruiter recruiter,
        IReadOnlyList<VerificationUploadFileInput> docsInput)
    {
        var errors = new Dictionary<string, string[]>();

        if (!command.AgreePrivacyPolicy)
            errors[nameof(command.AgreePrivacyPolicy)] = ["Vui lòng đồng ý điều khoản bảo mật và xử lý dữ liệu theo Nghị định 13/2023/NĐ-CP."];

        if (string.IsNullOrWhiteSpace(command.ContactPersonName) || command.ContactPersonName.Trim().Length > 150)
            errors[nameof(command.ContactPersonName)] = ["Vui lòng nhập họ tên người phụ trách tuyển dụng (tối đa 150 ký tự)."];

        if (string.IsNullOrWhiteSpace(command.ContactPersonRole) || command.ContactPersonRole.Trim().Length > 100)
            errors[nameof(command.ContactPersonRole)] = ["Vui lòng nhập vai trò / chức vụ (VD: Chủ hộ, Chủ quán, HR, Quản lý...)."];

        if (!RecruiterVerificationRules.IsValidVietnamesePhone(command.ContactPhone))
            errors[nameof(command.ContactPhone)] = ["Số điện thoại liên hệ xác minh không đúng định dạng Việt Nam."];

        if (!RecruiterVerificationRules.IsValidEmail(command.ContactEmail) || command.ContactEmail.Trim().Length > 150)
            errors[nameof(command.ContactEmail)] = ["Email liên hệ không hợp lệ."];

        if (string.IsNullOrWhiteSpace(command.WorkplaceAddress) || command.WorkplaceAddress.Trim().Length > 255)
            errors[nameof(command.WorkplaceAddress)] = ["Vui lòng nhập địa chỉ làm việc thực tế (tối đa 255 ký tự)."];

        if (docsInput.Count > MaxFileCount)
            errors["Documents"] = [$"Chỉ được tải lên tối đa {MaxFileCount} tệp minh chứng cho mỗi hồ sơ."];
        else
        {
            foreach (var doc in docsInput)
            {
                if (doc.Content is null || !doc.Content.CanRead || doc.FileSizeBytes <= 0 || doc.FileSizeBytes > MaxFileSizeBytes ||
                    ResolveFormatOrNull(doc.ContentType, doc.OriginalFileName) is null)
                {
                    errors["Documents"] = ["Tài liệu minh chứng chỉ hỗ trợ JPG, PNG, WEBP hoặc PDF (tối đa 5 MB/tệp)."];
                    break;
                }
            }
        }

        switch (command.EmployerType)
        {
            case RecruiterEmployerType.Individual:
                if (string.IsNullOrWhiteSpace(command.RelationToJob) || command.RelationToJob.Trim().Length > 150)
                    errors[nameof(command.RelationToJob)] = ["Vui lòng nêu rõ mối quan hệ với công việc tuyển dụng (VD: Phụ huynh, Chủ nhà...)."];

                if (string.IsNullOrWhiteSpace(command.RecruitmentPurpose) || command.RecruitmentPurpose.Trim().Length < 10 || command.RecruitmentPurpose.Trim().Length > 1000)
                    errors[nameof(command.RecruitmentPurpose)] = ["Vui lòng mô tả nhu cầu công việc dự kiến tuyển (10–1000 ký tự) để Manager đối soát."];

                if (!string.IsNullOrWhiteSpace(command.SocialProfileUrl) &&
                    (!RecruiterVerificationRules.IsValidHttpUrl(command.SocialProfileUrl) || command.SocialProfileUrl.Trim().Length > 500))
                    errors[nameof(command.SocialProfileUrl)] = ["Liên kết Facebook/Zalo/LinkedIn phải bắt đầu bằng http:// hoặc https://."];

                if (!string.IsNullOrWhiteSpace(command.BackupContactPhone) &&
                    !RecruiterVerificationRules.IsValidVietnamesePhone(command.BackupContactPhone))
                    errors[nameof(command.BackupContactPhone)] = ["Số điện thoại dự phòng không đúng định dạng Việt Nam."];

                var hasDeclaredCccd = !string.IsNullOrWhiteSpace(command.DeclaredCitizenId);
                if (hasDeclaredCccd)
                {
                    var normCccd = Regex.Replace(command.DeclaredCitizenId!.Trim(), @"\s+", "");
                    if (!Regex.IsMatch(normCccd, @"^\d{12}$"))
                        errors[nameof(command.DeclaredCitizenId)] = ["Số CCCD phải gồm đúng 12 chữ số."];
                }

                var hasExistingEkyc = !string.IsNullOrWhiteSpace(recruiter.CitizenIdHash);
                if (!hasExistingEkyc && !hasDeclaredCccd && docsInput.Count == 0)
                    errors[nameof(command.DeclaredCitizenId)] = ["Nhóm Cá nhân cần nhập số CCCD 12 số (hoặc đã xác thực eKYC) hoặc tải lên ảnh giấy tờ định danh."];
                break;

            case RecruiterEmployerType.HouseholdStore:
                if (string.IsNullOrWhiteSpace(command.StoreName) || command.StoreName.Trim().Length > 255)
                    errors[nameof(command.StoreName)] = ["Vui lòng nhập tên cửa hàng / quán / hộ kinh doanh."];

                if (string.IsNullOrWhiteSpace(command.OwnerOrManagerName) || command.OwnerOrManagerName.Trim().Length > 150)
                    errors[nameof(command.OwnerOrManagerName)] = ["Vui lòng nhập họ tên chủ cửa hàng hoặc người quản lý trực tiếp."];

                if (!string.IsNullOrWhiteSpace(command.HouseholdTaxCode) &&
                    !RecruiterVerificationRules.IsValidVietnameseTaxCode(command.HouseholdTaxCode))
                    errors[nameof(command.HouseholdTaxCode)] = ["Mã số thuế hộ kinh doanh phải gồm 10 chữ số (hoặc dạng 10-3 chữ số)."];

                if (!string.IsNullOrWhiteSpace(command.StorefrontPublicUrl) &&
                    (!RecruiterVerificationRules.IsValidHttpUrl(command.StorefrontPublicUrl) || command.StorefrontPublicUrl.Trim().Length > 500))
                    errors[nameof(command.StorefrontPublicUrl)] = ["Link Google Maps / Fanpage / Website quán phải bắt đầu bằng http:// hoặc https://."];

                if (string.IsNullOrWhiteSpace(command.HouseholdTaxCode) &&
                    string.IsNullOrWhiteSpace(command.StorefrontPublicUrl) &&
                    docsInput.Count == 0)
                {
                    errors[nameof(command.StorefrontPublicUrl)] = ["Vui lòng cung cấp ít nhất 1 kênh xác minh: Mã số thuế HKD, link Google Maps/Fanpage hoặc ảnh biển hiệu/ĐKHKD."];
                }
                break;

            case RecruiterEmployerType.Enterprise:
                if (string.IsNullOrWhiteSpace(command.LegalCompanyName) || command.LegalCompanyName.Trim().Length > 255)
                    errors[nameof(command.LegalCompanyName)] = ["Vui lòng nhập tên pháp lý đầy đủ theo Giấy chứng nhận ĐKDN."];

                if (!RecruiterVerificationRules.IsValidVietnameseTaxCode(command.EnterpriseTaxCode))
                    errors[nameof(command.EnterpriseTaxCode)] = ["Vui lòng nhập đúng Mã số thuế / Mã số doanh nghiệp (10 hoặc 13 chữ số)."];

                if (string.IsNullOrWhiteSpace(command.RegisteredHeadquartersAddress) || command.RegisteredHeadquartersAddress.Trim().Length > 255)
                    errors[nameof(command.RegisteredHeadquartersAddress)] = ["Vui lòng nhập địa chỉ trụ sở chính theo Giấy chứng nhận ĐKDN."];

                if (string.IsNullOrWhiteSpace(command.LegalRepresentativeName) || command.LegalRepresentativeName.Trim().Length > 150)
                    errors[nameof(command.LegalRepresentativeName)] = ["Vui lòng nhập họ tên Người đại diện pháp luật trên ĐKDN."];

                if (!string.IsNullOrWhiteSpace(command.CompanyWebsiteUrl) &&
                    (!RecruiterVerificationRules.IsValidHttpUrl(command.CompanyWebsiteUrl) || command.CompanyWebsiteUrl.Trim().Length > 500))
                    errors[nameof(command.CompanyWebsiteUrl)] = ["Website doanh nghiệp phải bắt đầu bằng http:// hoặc https://."];

                var isFreeMail = RecruiterVerificationRules.IsFreeWebmailDomain(command.ContactEmail);
                var isLegalRep = RecruiterVerificationRules.IsSamePersonName(command.ContactPersonName, command.LegalRepresentativeName);
                if (isFreeMail && !isLegalRep && docsInput.Count == 0)
                {
                    errors["Documents"] = ["Vì bạn dùng email cá nhân và không trùng tên Người đại diện pháp luật, vui lòng tải lên Giấy ĐKDN hoặc Giấy xác nhận/Ủy quyền nhân sự để tránh mạo danh doanh nghiệp."];
                }
                break;

            default:
                errors[nameof(command.EmployerType)] = ["Loại hình nhà tuyển dụng không hợp lệ."];
                break;
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }

    private static RecruiterVerificationRequest BuildEntity(
        SubmitRecruiterVerificationCommand command,
        Recruiter recruiter,
        string userId,
        string? citizenIdHash,
        string? normalizedCitizenId,
        List<(VerificationUploadFileInput Input, string Format, string Reference)> uploadedDocs,
        DateTime nowUtc)
    {
        var req = new RecruiterVerificationRequest
        {
            RecruiterId = userId,
            EmployerType = command.EmployerType,
            Status = RecruiterVerificationStatus.PendingReview,
            ContactPersonName = command.ContactPersonName.Trim(),
            ContactPersonRole = command.ContactPersonRole.Trim(),
            ContactPhone = RecruiterVerificationRules.NormalizePhone(command.ContactPhone),
            ContactEmail = command.ContactEmail.Trim(),
            WorkplaceAddress = command.WorkplaceAddress.Trim(),
            PrivacyConsentAtUtc = nowUtc,
            SubmittedAtUtc = nowUtc,
            Version = Guid.NewGuid()
        };

        switch (command.EmployerType)
        {
            case RecruiterEmployerType.Individual:
                req.RelationToJob = command.RelationToJob?.Trim();
                req.RecruitmentPurpose = command.RecruitmentPurpose?.Trim();
                req.SocialProfileUrl = NullIfEmpty(command.SocialProfileUrl);
                req.BackupContactPhone = string.IsNullOrWhiteSpace(command.BackupContactPhone)
                    ? null
                    : RecruiterVerificationRules.NormalizePhone(command.BackupContactPhone);
                req.CitizenIdMaskedSnapshot = recruiter.CitizenIdMasked;
                break;

            case RecruiterEmployerType.HouseholdStore:
                req.StoreName = command.StoreName?.Trim();
                req.OwnerOrManagerName = command.OwnerOrManagerName?.Trim();
                req.HouseholdTaxCode = string.IsNullOrWhiteSpace(command.HouseholdTaxCode)
                    ? null
                    : RecruiterVerificationRules.NormalizeTaxCode(command.HouseholdTaxCode);
                req.StorefrontPublicUrl = NullIfEmpty(command.StorefrontPublicUrl);
                break;

            case RecruiterEmployerType.Enterprise:
                req.LegalCompanyName = command.LegalCompanyName?.Trim();
                req.BrandName = NullIfEmpty(command.BrandName);
                req.EnterpriseTaxCode = RecruiterVerificationRules.NormalizeTaxCode(command.EnterpriseTaxCode);
                req.RegisteredHeadquartersAddress = command.RegisteredHeadquartersAddress?.Trim();
                req.BranchAddress = NullIfEmpty(command.BranchAddress);
                req.LegalRepresentativeName = command.LegalRepresentativeName?.Trim();
                req.CompanyWebsiteUrl = NullIfEmpty(command.CompanyWebsiteUrl);
                break;
        }

        foreach (var (input, _, reference) in uploadedDocs)
        {
            req.Documents.Add(new RecruiterVerificationDocument
            {
                DocumentType = input.DocumentType,
                StorageReference = reference,
                OriginalFileName = string.IsNullOrWhiteSpace(input.OriginalFileName) ? "document" : input.OriginalFileName.Trim(),
                ContentType = input.ContentType.Trim().ToLowerInvariant(),
                FileSizeBytes = input.FileSizeBytes,
                UploadedAtUtc = nowUtc
            });
        }

        return req;
    }

    private async Task CleanupUploadedAsync(IEnumerable<string> references, string recruiterId)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        foreach (var reference in references)
        {
            try
            {
                await documentStorage.DeleteUncommittedAsync(reference, recruiterId, cts.Token);
            }
            catch
            {
                _logger.LogWarning("Could not cleanup verification document {Reference} for recruiter {RecruiterId}.", reference, recruiterId);
            }
        }
    }

    private static string ResolveFormat(string? contentType, string? fileName)
        => ResolveFormatOrNull(contentType, fileName)
           ?? throw new AppException(ErrorCode.RecruiterVerificationDocumentFormatInvalid);

    private static string? ResolveFormatOrNull(string? contentType, string? fileName)
    {
        var ct = contentType?.Trim().ToLowerInvariant();
        if (ct == "image/jpeg" || ct == "image/jpg") return "jpg";
        if (ct == "image/png") return "png";
        if (ct == "image/webp") return "webp";
        if (ct == "application/pdf") return "pdf";

        var ext = Path.GetExtension(fileName ?? string.Empty).Trim().ToLowerInvariant();
        return ext switch
        {
            ".jpg" or ".jpeg" => "jpg",
            ".png" => "png",
            ".webp" => "webp",
            ".pdf" => "pdf",
            _ => null
        };
    }

    private static string? NullIfEmpty(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
