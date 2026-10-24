using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Jobs.Queries.GetFeaturedJobs;
using CampusJob.Application.Features.Jobs.Queries.GetJobDetail;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class JobsController : ControllerBase
{
    private readonly GetJobDetailHandler _getJobDetailHandler;
    private readonly GetFeaturedJobsHandler _getFeaturedJobsHandler;

    public JobsController(
        GetJobDetailHandler getJobDetailHandler,
        GetFeaturedJobsHandler getFeaturedJobsHandler)
    {
        _getJobDetailHandler = getJobDetailHandler;
        _getFeaturedJobsHandler = getFeaturedJobsHandler;
    }

    [HttpGet("featured")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<JobSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<JobSummaryDto>>> GetFeaturedJobs(
        [FromQuery] int limit = 6, 
        CancellationToken cancellationToken = default)
    {
        var result = await _getFeaturedJobsHandler.HandleAsync(new GetFeaturedJobsQuery(limit), cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("{id:long}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(JobDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JobDetailDto>> GetJobDetail(
        long id, 
        CancellationToken cancellationToken = default)
    {
        var result = await _getJobDetailHandler.HandleAsync(new GetJobDetailQuery(id), cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet]
    public IActionResult GetJobs([FromQuery] string? category, [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        return Ok(new { Page = page, PageSize = pageSize, Items = Array.Empty<object>() });
    }

    [HttpPost]
    public IActionResult CreateJob([FromBody] object request)
    {
        return Created("", new { Message = "Job created placeholder" });
    }
}
