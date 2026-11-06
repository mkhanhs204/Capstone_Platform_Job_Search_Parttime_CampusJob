using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to package.</summary>
public class Package : BaseEntity<long>
{
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int? NormalPostLimit { get; set; }
    public int? UrgentPostLimit { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Description { get; set; }
    public ICollection<RecruiterPackagePurchase> RecruiterPackagePurchases { get; set; } = new List<RecruiterPackagePurchase>();
}
