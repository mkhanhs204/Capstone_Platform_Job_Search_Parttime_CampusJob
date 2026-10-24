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
}
