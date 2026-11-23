using CampusJob.Application.Features.Matching.DTOs;
using CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;
using CampusJob.Application.Features.Preferences.Commands.UpdatePreferences;
using CampusJob.Application.Features.Preferences.DTOs;
using CampusJob.Application.Features.Preferences.Queries.GetMyPreferences;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/job-seekers/me/preferences")]
public class JobSeekerPreferencesController : ControllerBase
{
    private readonly GetMyPreferencesHandler _getMyPreferencesHandler;
    private readonly UpdateJobSeekerPreferencesHandler _updatePreferencesHandler;

    public JobSeekerPreferencesController(
        GetMyPreferencesHandler getMyPreferencesHandler,
        UpdateJobSeekerPreferencesHandler updatePreferencesHandler)
    {
        _getMyPreferencesHandler = getMyPreferencesHandler;
        _updatePreferencesHandler = updatePreferencesHandler;
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpGet("")]
    [ProducesResponseType(typeof(JobSeekerPreferencesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JobSeekerPreferencesDto>> GetMyPreferences(CancellationToken cancellationToken)
    {
        var result = await _getMyPreferencesHandler.HandleAsync(new GetMyPreferencesQuery(), cancellationToken);
        return Ok(result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpPut("")]
    [ProducesResponseType(typeof(JobSeekerPreferencesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JobSeekerPreferencesDto>> UpdateMyPreferences(
        [FromBody] UpdateJobSeekerPreferencesCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _updatePreferencesHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>
    /// Lấy danh sách việc làm phù hợp nhất (Matching Jobs) cho sinh viên hiện tại dựa trên Preferences và Lịch rảnh.
    /// Hỗ trợ cả 2 route: /api/job-seekers/me/matching-jobs và /api/job-seekers/me/preferences/matching-jobs
    /// </summary>
    [Authorize(Policy = "JobSeekerOnly")]
    [HttpGet("~/api/job-seekers/me/matching-jobs")]
    [HttpGet("matching-jobs")]
    [ProducesResponseType(typeof(IReadOnlyList<MatchingJobDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<MatchingJobDto>>> GetMyMatchingJobs(
        [FromServices] GetMatchingJobsHandler handler,
        [FromQuery] int limit = 10,
        [FromQuery] double? lat = null,
        [FromQuery] double? lng = null,
        [FromQuery] double? minScore = null,
        CancellationToken cancellationToken = default)
    {
        var query = new GetMatchingJobsQuery(Latitude: lat, Longitude: lng, Limit: limit);
        var result = await handler.HandleAsync(query, cancellationToken);
        if (!result.IsSuccess)
        {
            return Unauthorized(new { message = result.Error });
        }

        var items = result.Value;
        if (minScore.HasValue)
        {
            items = items.Where(j => j.MatchScore > minScore.Value).ToList();
        }
        return Ok(items);
    }
}
