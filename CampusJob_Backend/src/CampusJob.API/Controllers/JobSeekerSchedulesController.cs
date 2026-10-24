using CampusJob.Application.Features.Schedules.Commands.AddSpecificBusyDate;
using CampusJob.Application.Features.Schedules.Commands.DeleteSpecificBusyDate;
using CampusJob.Application.Features.Schedules.Commands.UpdateWeeklySchedule;
using CampusJob.Application.Features.Schedules.DTOs;
using CampusJob.Application.Features.Schedules.Queries.GetMySchedule;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/job-seekers/me/schedule")]
public class JobSeekerSchedulesController : ControllerBase
{
    private readonly GetMyScheduleHandler _getMyScheduleHandler;
    private readonly UpdateWeeklyScheduleHandler _updateWeeklyScheduleHandler;
    private readonly AddSpecificBusyDateHandler _addSpecificBusyDateHandler;
    private readonly DeleteSpecificBusyDateHandler _deleteSpecificBusyDateHandler;

    public JobSeekerSchedulesController(
        GetMyScheduleHandler getMyScheduleHandler,
        UpdateWeeklyScheduleHandler updateWeeklyScheduleHandler,
        AddSpecificBusyDateHandler addSpecificBusyDateHandler,
        DeleteSpecificBusyDateHandler deleteSpecificBusyDateHandler)
    {
        _getMyScheduleHandler = getMyScheduleHandler;
        _updateWeeklyScheduleHandler = updateWeeklyScheduleHandler;
        _addSpecificBusyDateHandler = addSpecificBusyDateHandler;
        _deleteSpecificBusyDateHandler = deleteSpecificBusyDateHandler;
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpGet("")]
    [ProducesResponseType(typeof(JobSeekerScheduleOverviewDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JobSeekerScheduleOverviewDto>> GetMySchedule(CancellationToken cancellationToken)
    {
        var result = await _getMyScheduleHandler.HandleAsync(new GetMyScheduleQuery(), cancellationToken);
        return Ok(result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpPut("weekly")]
    [ProducesResponseType(typeof(IReadOnlyList<WeeklyDayScheduleDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<WeeklyDayScheduleDto>>> UpdateMyWeeklySchedule(
        [FromBody] UpdateWeeklyScheduleCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _updateWeeklyScheduleHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpPost("specific-busy-dates")]
    [ProducesResponseType(typeof(SpecificBusyDateItemDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SpecificBusyDateItemDto>> AddSpecificBusyDate(
        [FromBody] AddSpecificBusyDateCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _addSpecificBusyDateHandler.HandleAsync(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpDelete("specific-busy-dates/{busyDateId:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteSpecificBusyDate(
        long busyDateId,
        CancellationToken cancellationToken)
    {
        await _deleteSpecificBusyDateHandler.HandleAsync(
            new DeleteSpecificBusyDateCommand(busyDateId),
            cancellationToken);

        return NoContent();
    }
}
