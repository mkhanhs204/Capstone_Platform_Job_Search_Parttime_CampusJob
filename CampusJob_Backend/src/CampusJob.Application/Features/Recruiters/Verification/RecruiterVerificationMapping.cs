using CampusJob.Application.Features.Recruiters.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Recruiters.Verification;

public static class RecruiterVerificationMapping
{
    public static RecruiterVerificationRequestDto ToDto(RecruiterVerificationRequest r)
    {
        var docs = r.Documents
            .OrderBy(d => d.Id)
            .Select(d => new RecruiterVerificationDocumentDto(
                d.Id,
                RecruiterVerificationRules.ToDocumentTypeCode(d.DocumentType),
                d.OriginalFileName,
                d.ContentType,
                d.FileSizeBytes,
                d.UploadedAtUtc))
            .ToArray();

        return new RecruiterVerificationRequestDto(
            Id: r.Id,
            RecruiterId: r.RecruiterId,
            CompanyName: r.Recruiter?.CompanyName ?? r.LegalCompanyName ?? r.StoreName ?? r.ContactPersonName,
            CompanyLogoUrl: r.Recruiter?.LogoUrl ?? r.Recruiter?.User?.AvatarUrl,
            RecruiterEmail: r.Recruiter?.User?.Email,
            EmployerType: RecruiterVerificationRules.ToEmployerTypeCode(r.EmployerType) ?? "ENTERPRISE",
            Status: RecruiterVerificationRules.ToStatusCode(r.Status),
            BadgeLabel: RecruiterVerificationRules.GetBadgeLabel(
                r.Status == CampusJob.Domain.Enums.RecruiterVerificationStatus.Verified,
                r.EmployerType),
            ContactPersonName: r.ContactPersonName,
            ContactPersonRole: r.ContactPersonRole,
            ContactPhone: r.ContactPhone,
            ContactEmail: r.ContactEmail,
            WorkplaceAddress: r.WorkplaceAddress,
            RelationToJob: r.RelationToJob,
            RecruitmentPurpose: r.RecruitmentPurpose,
            SocialProfileUrl: r.SocialProfileUrl,
            BackupContactPhone: r.BackupContactPhone,
            CitizenIdMaskedSnapshot: r.CitizenIdMaskedSnapshot ?? r.Recruiter?.CitizenIdMasked,
            StoreName: r.StoreName,
            OwnerOrManagerName: r.OwnerOrManagerName,
            HouseholdTaxCode: r.HouseholdTaxCode,
            StorefrontPublicUrl: r.StorefrontPublicUrl,
            LegalCompanyName: r.LegalCompanyName,
            BrandName: r.BrandName,
            EnterpriseTaxCode: r.EnterpriseTaxCode,
            RegisteredHeadquartersAddress: r.RegisteredHeadquartersAddress,
            BranchAddress: r.BranchAddress,
            LegalRepresentativeName: r.LegalRepresentativeName,
            CompanyWebsiteUrl: r.CompanyWebsiteUrl,
            PrivacyConsentAtUtc: r.PrivacyConsentAtUtc,
            SubmittedAtUtc: r.SubmittedAtUtc,
            ReviewedByManagerId: r.ReviewedByManagerId,
            ReviewedAtUtc: r.ReviewedAtUtc,
            ReviewNotes: r.ReviewNotes,
            RejectionReason: r.RejectionReason,
            Version: r.Version,
            HasEkycVerified: !string.IsNullOrWhiteSpace(r.Recruiter?.CitizenIdHash),
            VerifiedFullName: r.Recruiter?.VerifiedFullName,
            Documents: docs);
    }

    public static RecruiterProfileDto ToProfileDto(Recruiter recruiter)
    {
        var location = recruiter.GetCompanyMapLocation();
        return new RecruiterProfileDto(
            Id: recruiter.Id,
            CompanyName: recruiter.CompanyName,
            CompanyAddress: recruiter.CompanyAddress,
            Description: recruiter.Description,
            LogoUrl: recruiter.LogoUrl,
            WebsiteUrl: recruiter.WebsiteUrl,
            IsVerified: recruiter.IsVerified,
            CitizenIdMasked: recruiter.CitizenIdMasked,
            VerifiedFullName: recruiter.VerifiedFullName,
            CccdExpiryDate: recruiter.CccdExpiryDate,
            VerifiedAtUtc: recruiter.VerifiedAtUtc,
            PrivacyConsentAtUtc: recruiter.PrivacyConsentAtUtc,
            EmployerType: RecruiterVerificationRules.ToEmployerTypeCode(recruiter.EmployerType),
            VerificationStatus: RecruiterVerificationRules.ToStatusCode(recruiter.VerificationStatus),
            VerifiedEmployerType: RecruiterVerificationRules.ToEmployerTypeCode(recruiter.VerifiedEmployerType),
            VerifiedBadgeLabel: RecruiterVerificationRules.GetBadgeLabel(recruiter.IsVerified, recruiter.VerifiedEmployerType),
            VerifiedTaxCode: recruiter.VerifiedTaxCode,
            ContactPhone: recruiter.ContactPhone,
            ContactEmail: recruiter.ContactEmail,
            HasContactMethod: recruiter.HasContactMethod(),
            Latitude: location?.Latitude,
            Longitude: location?.Longitude);
    }
}
