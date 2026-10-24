using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.SavedJobs.Commands.RemoveSavedJob;
using CampusJob.Application.Features.SavedJobs.Commands.SaveJob;
using CampusJob.Application.Features.SavedJobs.DTOs;
using CampusJob.Application.Features.SavedJobs.Queries.GetMySavedJobs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/job-seekers/me/saved-jobs")]
[Authorize(Policy = "JobSeekerOnly")]
public class SavedJobsController : ControllerBase
{
    private readonly SaveJobHandler _saveJobHandler;
    private readonly RemoveSavedJobHandler _removeSavedJobHandler;
    private readonly GetMySavedJobsHandler _getMySavedJobsHandler;

    public SavedJobsController(
        SaveJobHandler saveJobHandler,
        RemoveSavedJobHandler removeSavedJobHandler,
        GetMySavedJobsHandler getMySavedJobsHandler)
    {
        _saveJobHandler = saveJobHandler;
        _removeSavedJobHandler = removeSavedJobHandler;
        _getMySavedJobsHandler = getMySavedJobsHandler;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PaginatedResult<SavedJobDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PaginatedResult<SavedJobDto>>> GetMySavedJobs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await _getMySavedJobsHandler.HandleAsync(new GetMySavedJobsQuery(page, pageSize), cancellationToken);
        return Ok(result.Value);
    }

    [HttpPost("{jobId:long}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SaveJob(long jobId, CancellationToken cancellationToken)
    {
        var result = await _saveJobHandler.HandleAsync(new SaveJobCommand(jobId), cancellationToken);
        return Ok(new { Message = result.Value });
    }

    [HttpDelete("{jobId:long}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveSavedJob(long jobId, CancellationToken cancellationToken)
    {
        var result = await _removeSavedJobHandler.HandleAsync(new RemoveSavedJobCommand(jobId), cancellationToken);
        return Ok(new { Message = result.Value });
    }
}
