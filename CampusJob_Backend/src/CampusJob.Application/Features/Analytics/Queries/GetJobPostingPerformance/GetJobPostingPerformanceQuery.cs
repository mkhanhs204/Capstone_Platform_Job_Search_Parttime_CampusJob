using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace CampusJob.Application.Features.Analytics.Queries.GetJobPostingPerformance;

public sealed class GetJobPostingPerformanceQuery : AnalyticsDateRangeQuery
{
    public int? CategoryId { get; set; }
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? RecruiterId { get; set; }
    public JobStatus? Status { get; set; }
    public JobPerformanceSort SortBy { get; set; } = JobPerformanceSort.Applications;
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
