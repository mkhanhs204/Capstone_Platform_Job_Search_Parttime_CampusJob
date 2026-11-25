namespace CampusJob.Application.Features.Jobs.Queries.GetJobsList
{
    public record GetJobsListQuery(
        string? Keyword = null,
        int? CategoryId = null,
        List<int>? CategoryIds = null,
        string? Categories = null,
        decimal? MinSalary = null,
        decimal? MaxSalary = null,
        bool? Urgent = null,
        DateOnly? WorkDate = null,
        TimeSpan? StartTime = null,
        TimeSpan? EndTime = null,
        double? Latitude = null,
        double? Longitude = null,
        double? RadiusKm = null,
        string? SortBy = "createdAt",
        string? SortOrder = "desc",
        int Page = 1,
        int PageSize = 10,
        CampusJob.Domain.Enums.JobType? JobType = null,
        bool? IsRemote = null,
        string? ProvinceCode = null,
        string? DistrictCode = null,
        string? ProvinceName = null,
        string? DistrictName = null,
        string? WardCode = null,
        string? LegacyDistrictCode = null,
        string? LegacyDistrictName = null
    );
}
