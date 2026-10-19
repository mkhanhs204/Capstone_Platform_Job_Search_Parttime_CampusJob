using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyProfileWorkspace;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/job-seekers")]
public class JobSeekersController : ControllerBase
{
    private readonly GetMyProfileWorkspaceHandler _getMyProfileWorkspaceHandler;

    public JobSeekersController(GetMyProfileWorkspaceHandler getMyProfileWorkspaceHandler)
    {
        _getMyProfileWorkspaceHandler = getMyProfileWorkspaceHandler;
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpGet("me/profile")]
    [ProducesResponseType(typeof(ProfileWorkspaceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProfileWorkspaceDto>> GetMyProfile(
        CancellationToken cancellationToken)
    {
        var result = await _getMyProfileWorkspaceHandler.HandleAsync(
            new GetMyProfileWorkspaceQuery(),
            cancellationToken);

        return Ok(result.Value);
    }

    [HttpPut("{id}/profile")]
    public IActionResult UpdateProfile(string id)
    {
        return Ok(new { Id = id, Message = "JobSeeker profile updated" });
    }

    [HttpGet("{id}/schedule")]
    public IActionResult GetSchedule(string id)
    {
        return Ok(new { Id = id, Message = "JobSeeker schedule placeholder" });
    }
}
