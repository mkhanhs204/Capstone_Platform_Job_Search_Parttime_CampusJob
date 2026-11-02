using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Applications.Commands.ApplyForShift;
using CampusJob.Application.Features.Applications.Commands.WithdrawApplication;
using CampusJob.Application.Features.Applications.DTOs;
using CampusJob.Application.Features.Applications.Queries.GetApplicationDetail;
using CampusJob.Application.Features.Applications.Queries.GetApplicationCvAccess;
using CampusJob.Application.Features.Applications.Queries.GetMyApplications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ApplicationsController : ControllerBase
{
    private readonly ApplyForShiftHandler _applyHandler;
    private readonly WithdrawApplicationHandler _withdrawHandler;
    private readonly GetMyApplicationsHandler _getMyApplicationsHandler;
    private readonly GetApplicationDetailHandler _getDetailHandler;
    private readonly GetApplicationCvAccessHandler _getCvAccessHandler;

    public ApplicationsController(
        ApplyForShiftHandler applyHandler,
        WithdrawApplicationHandler withdrawHandler,
        GetMyApplicationsHandler getMyApplicationsHandler,
        GetApplicationDetailHandler getDetailHandler,
        GetApplicationCvAccessHandler getCvAccessHandler)
    {
        _applyHandler = applyHandler;
        _withdrawHandler = withdrawHandler;
        _getMyApplicationsHandler = getMyApplicationsHandler;
        _getDetailHandler = getDetailHandler;
        _getCvAccessHandler = getCvAccessHandler;
    }

    [HttpPost]
    public async Task<IActionResult> Apply([FromBody] ApplyForShiftCommand command, CancellationToken cancellationToken)
    {
        var result = await _applyHandler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
        {
            return BadRequest(new { Message = result.Error });
        }
        return CreatedAtAction(nameof(GetDetail), new { id = result.Value }, result.Value);
    }

    [HttpPost("{id:long}/withdraw")]
    public async Task<IActionResult> Withdraw(long id, [FromQuery] string jobSeekerId, CancellationToken cancellationToken)
    {
        var command = new WithdrawApplicationCommand(id, jobSeekerId);
        var result = await _withdrawHandler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
        {
            return BadRequest(new { Message = result.Error });
        }
        return NoContent();
    }

    [HttpGet("my-applications")]
    [Authorize(Policy = "JobSeekerOnly")]
    public async Task<ActionResult<PaginatedResult<ApplicationDto>>> GetMyApplications(
        [FromQuery] GetMyApplicationsQuery query, CancellationToken cancellationToken)
    {
        var result = await _getMyApplicationsHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("{id:long}")]
    [Authorize(Policy = "JobSeekerOnly")]
    public async Task<ActionResult<ApplicationDetailDto>> GetDetail(long id, CancellationToken cancellationToken)
    {
        var query = new GetApplicationDetailQuery(id);
        var result = await _getDetailHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("{id:long}/cv/access")]
    [Authorize(Policy = "JobSeekerOnly")]
    public async Task<ActionResult<ApplicationCvAccessDto>> GetCvAccess(
        long id, [FromQuery] bool download = false, CancellationToken cancellationToken = default)
    {
        var result = await _getCvAccessHandler.HandleAsync(new GetApplicationCvAccessQuery(id, download), cancellationToken);
        return Ok(result.Value);
    }
}
