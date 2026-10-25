using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to recruiter.</summary>
public class Recruiter : BaseEntity<string>
{
    public string CompanyName { get; set; } = string.Empty;
    public string? CompanyAddress { get; set; }
    public Point Location { get; set; } = null!;
    public string? Description { get; set; }
    public string? LogoUrl { get; set; }
    public string? WebsiteUrl { get; set; }
    public bool IsVerified { get; set; } = false;

    /// <summary>HMAC-SHA256 hash of 12-digit CCCD with server secret key (Unique index for anti-fraud/ban-evasion).</summary>
    public string? CitizenIdHash { get; set; }

    /// <summary>Masked CCCD number for safe display (e.g., 001*****2345).</summary>
    public string? CitizenIdMasked { get; set; }

    /// <summary>AES-256-GCM encrypted CCCD payload (Base64) for legal compliance/audit only.</summary>
    public string? CitizenIdEncrypted { get; set; }

    /// <summary>Full name extracted and verified from CCCD.</summary>
    public string? VerifiedFullName { get; set; }

    /// <summary>Expiry date extracted from CCCD.</summary>
    public DateOnly? CccdExpiryDate { get; set; }

    /// <summary>Biometric face matching similarity score (0.00 - 100.00).</summary>
    public decimal? FaceMatchScore { get; set; }

    /// <summary>UTC timestamp when eKYC verification succeeded.</summary>
    public DateTime? VerifiedAtUtc { get; set; }

    /// <summary>UTC timestamp when recruiter explicitly consented to personal data processing (Decree 13/2023/ND-CP).</summary>
    public DateTime? PrivacyConsentAtUtc { get; set; }

    public User User { get; set; } = null!;
    public ICollection<Job> Jobs { get; set; } = new List<Job>();
    public ICollection<RecruiterPackagePurchase> RecruiterPackagePurchases { get; set; } = new List<RecruiterPackagePurchase>();
    public RecruiterQuota? RecruiterQuota { get; set; }
    public ICollection<RecruiterQuotaLedger> RecruiterQuotaLedgers { get; set; } = new List<RecruiterQuotaLedger>();
}
