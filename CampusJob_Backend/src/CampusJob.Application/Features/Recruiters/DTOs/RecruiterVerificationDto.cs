namespace CampusJob.Application.Features.Recruiters.DTOs;

public record RecruiterVerificationDocumentDto(
    long Id,
    string DocumentType,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes,
    DateTime UploadedAtUtc
);

public record RecruiterVerificationRequestDto(
    long Id,
    string RecruiterId,
    string CompanyName,
    string? CompanyLogoUrl,
    string? RecruiterEmail,
    string EmployerType,
    string Status,
    string? BadgeLabel,
    string ContactPersonName,
    string ContactPersonRole,
    string ContactPhone,
    string ContactEmail,
    string WorkplaceAddress,
    string? RelationToJob,
    string? RecruitmentPurpose,
    string? SocialProfileUrl,
    string? BackupContactPhone,
    string? CitizenIdMaskedSnapshot,
    string? StoreName,
    string? OwnerOrManagerName,
    string? HouseholdTaxCode,
    string? StorefrontPublicUrl,
    string? LegalCompanyName,
    string? BrandName,
    string? EnterpriseTaxCode,
    string? RegisteredHeadquartersAddress,
    string? BranchAddress,
    string? LegalRepresentativeName,
    string? CompanyWebsiteUrl,
    DateTime PrivacyConsentAtUtc,
    DateTime SubmittedAtUtc,
    string? ReviewedByManagerId,
    DateTime? ReviewedAtUtc,
    string? ReviewNotes,
    string? RejectionReason,
    Guid Version,
    bool HasEkycVerified,
    string? VerifiedFullName,
    IReadOnlyList<RecruiterVerificationDocumentDto> Documents
);

public record RecruiterVerificationSummaryDto(
    bool IsVerified,
    string? EmployerType,
    string VerificationStatus,
    string? VerifiedEmployerType,
    string? VerifiedBadgeLabel,
    string? VerifiedTaxCode,
    DateTime? VerifiedAtUtc,
    string? CitizenIdMasked,
    string? VerifiedFullName,
    RecruiterVerificationRequestDto? LatestRequest,
    IReadOnlyList<RecruiterVerificationRequestDto> History
);

public record RecruiterVerificationQueueResponseDto(
    IReadOnlyList<RecruiterVerificationRequestDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int PendingCount,
    int VerifiedCount,
    int ChangesRequestedCount,
    int RejectedCount,
    int RevokedCount
);
