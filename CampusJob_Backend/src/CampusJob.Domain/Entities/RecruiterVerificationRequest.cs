using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

public class RecruiterVerificationRequest : BaseEntity<long>
{
    public string RecruiterId { get; set; } = string.Empty;
    public RecruiterEmployerType EmployerType { get; set; }
    public RecruiterVerificationStatus Status { get; set; } = RecruiterVerificationStatus.PendingReview;

    // Common contact & workplace fields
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
    public string? CitizenIdMaskedSnapshot { get; set; }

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

    // Consent & Manager review audit
    public DateTime PrivacyConsentAtUtc { get; set; }
    public DateTime SubmittedAtUtc { get; set; }
    public string? ReviewedByManagerId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? ReviewNotes { get; set; }
    public string? RejectionReason { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();

    public Recruiter Recruiter { get; set; } = null!;
    public User? ReviewedByManager { get; set; }
    public ICollection<RecruiterVerificationDocument> Documents { get; set; } = new List<RecruiterVerificationDocument>();
}
