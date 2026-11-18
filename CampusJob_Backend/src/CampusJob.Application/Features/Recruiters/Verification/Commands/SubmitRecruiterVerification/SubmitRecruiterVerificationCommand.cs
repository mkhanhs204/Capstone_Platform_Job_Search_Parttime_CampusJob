using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Recruiters.Verification.Commands.SubmitRecruiterVerification;

public sealed record VerificationUploadFileInput(
    Stream Content,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes,
    RecruiterVerificationDocumentType DocumentType
);

public sealed record SubmitRecruiterVerificationCommand(
    RecruiterEmployerType EmployerType,
    bool AgreePrivacyPolicy,
    string ContactPersonName,
    string ContactPersonRole,
    string ContactPhone,
    string ContactEmail,
    string WorkplaceAddress,
    // Group 1: INDIVIDUAL
    string? RelationToJob = null,
    string? RecruitmentPurpose = null,
    string? SocialProfileUrl = null,
    string? BackupContactPhone = null,
    string? DeclaredCitizenId = null,
    // Group 2: HOUSEHOLD_STORE
    string? StoreName = null,
    string? OwnerOrManagerName = null,
    string? HouseholdTaxCode = null,
    string? StorefrontPublicUrl = null,
    // Group 3: ENTERPRISE
    string? LegalCompanyName = null,
    string? BrandName = null,
    string? EnterpriseTaxCode = null,
    string? RegisteredHeadquartersAddress = null,
    string? BranchAddress = null,
    string? LegalRepresentativeName = null,
    string? CompanyWebsiteUrl = null,
    // Uploaded proofs
    IReadOnlyList<VerificationUploadFileInput>? Documents = null
);
