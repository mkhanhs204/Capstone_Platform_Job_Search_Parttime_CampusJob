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
    public User User { get; set; } = null!;
    public ICollection<Job> Jobs { get; set; } = new List<Job>();
    public ICollection<RecruiterPackagePurchase> RecruiterPackagePurchases { get; set; } = new List<RecruiterPackagePurchase>();
    public RecruiterQuota? RecruiterQuota { get; set; }
    public ICollection<RecruiterQuotaLedger> RecruiterQuotaLedgers { get; set; } = new List<RecruiterQuotaLedger>();
}
