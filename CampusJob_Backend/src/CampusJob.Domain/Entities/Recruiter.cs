using CampusJob.Domain.Common;

namespace CampusJob.Domain.Entities;

public class Recruiter : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public string CompanyName { get; set; } = string.Empty;
    public string? CompanyDescription { get; set; }
    public string? CompanyWebsite { get; set; }
    public string? BusinessLicenseUrl { get; set; }
    public bool IsVerified { get; set; }

    public ICollection<Job> Jobs { get; set; } = new List<Job>();
    public ICollection<PostingQuota> Quotas { get; set; } = new List<PostingQuota>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
