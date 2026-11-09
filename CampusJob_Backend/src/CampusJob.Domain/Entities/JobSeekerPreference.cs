using System.ComponentModel.DataAnnotations.Schema;
using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to jobseeker_preferences.</summary>
public class JobSeekerPreference
{
    public string JobSeekerId { get; set; } = string.Empty;
    public decimal? ExpectedSalaryMin { get; set; }
    public decimal MaxDistanceKm { get; set; } = 10.00m;
    public decimal WeightDistance { get; set; } = 1.00m;
    public decimal WeightSalary { get; set; } = 1.00m;
    public decimal WeightCategory { get; set; } = 1.00m;
    [NotMapped]
    public decimal WeightSchedule { get; set; } = 1.00m;
    public JobSeeker JobSeeker { get; set; } = null!;
}
