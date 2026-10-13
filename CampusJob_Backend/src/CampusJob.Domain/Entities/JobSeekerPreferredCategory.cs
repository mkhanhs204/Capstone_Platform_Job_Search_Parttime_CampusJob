using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to jobseeker_preferred_categories.</summary>
public class JobSeekerPreferredCategory
{
    public string JobSeekerId { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public JobSeeker JobSeeker { get; set; } = null!;
    public Category Category { get; set; } = null!;
}
