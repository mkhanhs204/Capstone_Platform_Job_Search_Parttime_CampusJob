using CampusJob.Application.Features.JobDiscovery.DTOs;
using CampusJob.Application.Features.JobDiscovery.Queries.GetAreaCounts;
using CampusJob.Application.Features.JobDiscovery.Queries.GetLocationJobs;
using CampusJob.Application.Features.JobDiscovery.Queries.GetReferenceAreas;
using CampusJob.Application.Features.JobDiscovery.Queries.SearchJobDiscovery;
using CampusJob.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/job-discovery")]
[EnableRateLimiting("MapDiscovery")]
public sealed class JobDiscoveryController : ControllerBase
{
    private readonly SearchJobDiscoveryHandler _searchHandler;
    private readonly GetLocationJobsHandler _getLocationJobsHandler;
    private readonly GetAreaCountsHandler _getAreaCountsHandler;
    private readonly GetReferenceAreasHandler _getReferenceAreasHandler;

    public JobDiscoveryController(
        SearchJobDiscoveryHandler searchHandler,
        GetLocationJobsHandler getLocationJobsHandler,
        GetAreaCountsHandler getAreaCountsHandler,
        GetReferenceAreasHandler getReferenceAreasHandler)
    {
        _searchHandler = searchHandler;
        _getLocationJobsHandler = getLocationJobsHandler;
        _getAreaCountsHandler = getAreaCountsHandler;
        _getReferenceAreasHandler = getReferenceAreasHandler;
    }

    [HttpPost("search")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SearchJobDiscoveryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<SearchJobDiscoveryResponse>> Search(
        [FromBody] SearchJobDiscoveryRequest? request,
        CancellationToken cancellationToken = default)
    {
        var result = await _searchHandler.HandleAsync(request ?? new SearchJobDiscoveryRequest(), cancellationToken);
        return Ok(result.Value);
    }

    [HttpPost("location-jobs")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(GetLocationJobsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<GetLocationJobsResponse>> GetLocationJobs(
        [FromBody] GetLocationJobsRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await _getLocationJobsHandler.HandleAsync(request, cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("area-counts")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(GetAreaCountsResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<GetAreaCountsResponse>> GetAreaCounts(
        [FromQuery] string? provinceCode = "01",
        [FromQuery] string level = "ward",
        [FromQuery] string? keyword = null,
        [FromQuery] string? categoryIds = null,
        [FromQuery] JobType? jobType = null,
        [FromQuery] bool? urgent = null,
        [FromQuery] decimal? minSalary = null,
        [FromQuery] decimal? maxSalary = null,
        [FromQuery] SalaryType? salaryType = null,
        [FromQuery] DateOnly? workDate = null,
        [FromQuery] TimeSpan? startTime = null,
        [FromQuery] TimeSpan? endTime = null,
        CancellationToken cancellationToken = default)
    {
        var parsedCats = string.IsNullOrWhiteSpace(categoryIds)
            ? null
            : categoryIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => int.TryParse(s, out var n) ? n : 0)
                .Where(n => n > 0)
                .ToArray();

        var filters = new JobDiscoveryFilterDto(
            Keyword: keyword,
            CategoryIds: parsedCats,
            JobType: jobType,
            Urgent: urgent,
            MinSalary: minSalary,
            MaxSalary: maxSalary,
            SalaryType: salaryType,
            WorkDate: workDate,
            StartTime: startTime,
            EndTime: endTime,
            ProvinceCode: provinceCode);

        var result = await _getAreaCountsHandler.HandleAsync(
            new GetAreaCountsQuery(provinceCode, level, filters),
            cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("reference-areas")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(GetReferenceAreasResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<GetReferenceAreasResponse>> GetReferenceAreas(
        [FromQuery] string? provinceCode = null,
        [FromQuery(Name = "q")] string? keyword = null,
        CancellationToken cancellationToken = default)
    {
        var result = await _getReferenceAreasHandler.HandleAsync(
            new GetReferenceAreasQuery(provinceCode, keyword),
            cancellationToken);
        return Ok(result.Value);
    }
}
