using System.Security.Claims;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Report.Commands.CreateReport;
using CampusJob.Application.Features.Report.Commands.UpdateReportStatus;
using CampusJob.Application.Features.Report.Queries.GetReportDetail;
using CampusJob.Application.Features.Report.Queries.GetReports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Authorize]
[Route("api/reports")]
public sealed class ReportsController(
    CreateReportHandler createHandler,
    GetReportsHandler listHandler,
    GetReportDetailHandler detailHandler,
    UpdateReportStatusHandler statusHandler) : ControllerBase
{
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? User.FindFirstValue("sub")
        ?? throw new AppException(ErrorCode.AuthenticationRequired);

    private bool CanManage => User.IsInRole("ADMIN") || User.IsInRole("MANAGER");

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateReportCommand command, CancellationToken cancellationToken)
    {
        var result = await createHandler.HandleAsync(command, CurrentUserId, cancellationToken);
        return StatusCode(StatusCodes.Status201Created,new {id = result.Value});
    }

    [HttpGet]
    [Authorize(Policy = "ManagerOrAdmin")]
    public async Task<IActionResult> Get([FromQuery] GetReportsQuery query, CancellationToken cancellationToken)
    {
        var result = await listHandler.HandleAsync(query, CurrentUserId, CanManage, cancellationToken: cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("mine")]
    public async Task<IActionResult> GetMine([FromQuery] GetReportsQuery query, CancellationToken cancellationToken)
    {
        var result = await listHandler.HandleAsync(query, CurrentUserId, CanManage, mine: true, cancellationToken: cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(long id, CancellationToken cancellationToken)
    {
        var result = await detailHandler.HandleAsync(id, CurrentUserId, CanManage, cancellationToken);
        return Ok(result.Value);
    }

    [HttpPatch("{id:long}/status")]
    [Authorize(Policy = "ManagerOrAdmin")]
    public async Task<IActionResult> UpdateStatus(long id, [FromBody] UpdateReportStatusCommand command,
        CancellationToken cancellationToken)
    {
        await statusHandler.HandleAsync(id, command, CurrentUserId, CanManage, cancellationToken);
        return NoContent();
    }
}
