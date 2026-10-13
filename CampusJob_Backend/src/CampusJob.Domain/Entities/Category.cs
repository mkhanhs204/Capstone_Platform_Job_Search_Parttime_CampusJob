using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to categories.</summary>
public class Category : BaseEntity<int>
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ICollection<JobSeekerPreferredCategory> JobSeekerPreferredCategories { get; set; } = new List<JobSeekerPreferredCategory>();
    public ICollection<Job> Jobs { get; set; } = new List<Job>();
}
