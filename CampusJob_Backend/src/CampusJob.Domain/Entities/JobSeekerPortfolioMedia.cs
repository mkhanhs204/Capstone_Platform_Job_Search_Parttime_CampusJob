using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to jobseeker_portfolio_media.</summary>
public class JobSeekerPortfolioMedia : BaseEntity<long>
{
    public string JobSeekerId { get; set; } = string.Empty;
    public PortfolioMediaType MediaType { get; set; }
    public string MediaUrl { get; set; } = string.Empty;
    public string? Caption { get; set; }
    public int DisplayOrder { get; set; } = 0;
    public JobSeeker JobSeeker { get; set; } = null!;
}
