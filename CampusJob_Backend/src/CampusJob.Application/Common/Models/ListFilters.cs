namespace CampusJob.Application.Common.Models;

public abstract class ListFilters
{
    public string? Search { get; set; }
    public DateTime? FromDateUtc { get; set; }
    public DateTime? ToDateUtc { get; set; }
}
