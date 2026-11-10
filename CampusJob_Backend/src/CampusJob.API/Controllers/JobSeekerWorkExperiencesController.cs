using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.CreateWorkExperience;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.DeleteWorkExperience;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.UpdateWorkExperience;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyWorkExperience;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyWorkExperiences;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Authorize(Policy = "JobSeekerOnly")]
[Route("api/job-seekers/me/profile/work-experiences")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
public sealed class JobSeekerWorkExperiencesController(
    GetMyWorkExperiencesHandler listHandler, GetMyWorkExperienceHandler getHandler,
    CreateWorkExperienceHandler createHandler, UpdateWorkExperienceHandler updateHandler,
    DeleteWorkExperienceHandler deleteHandler) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PaginatedResult<WorkExperienceDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResult<WorkExperienceDto>>> List(
        [FromQuery] GetMyWorkExperiencesQuery query, CancellationToken cancellationToken)
    {
        var result = await listHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("{id:long}")]
    [ProducesResponseType(typeof(WorkExperienceDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<WorkExperienceDto>> Get(long id, CancellationToken cancellationToken)
    {
        var result = await getHandler.HandleAsync(new GetMyWorkExperienceQuery(id), cancellationToken);
        return Ok(result.Value);
    }

    [HttpPost]
    [ProducesResponseType(typeof(WorkExperienceDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<WorkExperienceDto>> Create([FromBody] CreateWorkExperienceCommand command,
        CancellationToken cancellationToken)
    {
        var result = await createHandler.HandleAsync(command, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = result.Value.Id }, result.Value);
    }

    [HttpPut("{id:long}")]
    [ProducesResponseType(typeof(WorkExperienceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkExperienceDto>> Update(long id, [FromBody] UpdateWorkExperienceCommand command,
        CancellationToken cancellationToken)
    {
        var result = await updateHandler.HandleAsync(id, command, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Delete an owned experience using its latest version after user confirmation.</summary>
    [HttpDelete("{id:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(long id, [FromQuery] Guid version, CancellationToken cancellationToken)
    {
        await deleteHandler.HandleAsync(new DeleteWorkExperienceCommand(id, version), cancellationToken);
        return NoContent();
    }
}
