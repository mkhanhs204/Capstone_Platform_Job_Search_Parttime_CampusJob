using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;
using CampusJob.Domain.ValueObjects;
using NetTopologySuite.Geometries;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to recruiter.</summary>
public class Recruiter : BaseEntity<string>
{
    private const double DefaultLatitude = 21.0278;
    private const double DefaultLongitude = 105.8342;

    public string CompanyName { get; set; } = string.Empty;
    public string? CompanyAddress { get; set; }
    public Point Location { get; set; } = null!;
    public string? Description { get; set; }
    public string? LogoUrl { get; set; }
    public string? WebsiteUrl { get; set; }
    public string? ContactPhone { get; set; }
    public string? ContactEmail { get; set; }
    public bool IsVerified { get; set; } = false;
    public RecruiterEmployerType? EmployerType { get; set; }
    public RecruiterVerificationStatus VerificationStatus { get; set; } = RecruiterVerificationStatus.Unverified;
    public RecruiterEmployerType? VerifiedEmployerType { get; set; }
    public string? VerifiedTaxCode { get; set; }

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

    /// <summary>UTC timestamp when CCCD verification succeeded.</summary>
    public DateTime? VerifiedAtUtc { get; set; }

    /// <summary>UTC timestamp when recruiter explicitly consented to personal data processing (Decree 13/2023/ND-CP).</summary>
    public DateTime? PrivacyConsentAtUtc { get; set; }

    /// <summary>Số lần tin tuyển dụng của nhà tuyển dụng bị từ chối thẳng (cảnh cáo vi phạm). Đủ 5 lần hệ thống tự động khóa tài khoản.</summary>
    public int JobRejectionWarningCount { get; set; } = 0;

    public User User { get; set; } = null!;
    public ICollection<Job> Jobs { get; set; } = new List<Job>();
    public ICollection<RecruiterPackagePurchase> RecruiterPackagePurchases { get; set; } = new List<RecruiterPackagePurchase>();
    public RecruiterQuota? RecruiterQuota { get; set; }
    public ICollection<RecruiterQuotaLedger> RecruiterQuotaLedgers { get; set; } = new List<RecruiterQuotaLedger>();
    public ICollection<RecruiterVerificationRequest> VerificationRequests { get; set; } = new List<RecruiterVerificationRequest>();

    public bool HasContactMethod() =>
        !string.IsNullOrWhiteSpace(ContactPhone) || !string.IsNullOrWhiteSpace(ContactEmail);

    public bool HasCompletePublishingProfile() =>
        !string.IsNullOrWhiteSpace(CompanyName) &&
        !string.IsNullOrWhiteSpace(CompanyAddress) &&
        !string.IsNullOrWhiteSpace(Description) &&
        HasContactMethod();

    public static Point CreateDefaultLocation() => new(DefaultLongitude, DefaultLatitude) { SRID = 4326 };

    public static bool IsValidCompanyLocation(double latitude, double longitude) =>
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180 &&
        (Math.Abs(latitude) > 1e-6 || Math.Abs(longitude) > 1e-6);

    public GeoLocation? GetCompanyMapLocation()
    {
        if (string.IsNullOrWhiteSpace(CompanyAddress) || Location is not { IsEmpty: false } point ||
            !IsValidCompanyLocation(point.Y, point.X) || (point.Y == DefaultLatitude && point.X == DefaultLongitude))
            return null;

        return new GeoLocation(point.Y, point.X);
    }
}
