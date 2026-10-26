using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Moderation.Commands.ModerationJobContent;
using CampusJob.Application.Features.Moderation.Queries.GetHistoryJobs;
using CampusJob.Application.Features.Moderation.Queries.GetPendingJobs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace CampusJob.API.Controllers;

[ApiController]
[Authorize(Policy = "ManagerOrAdmin")]
[Route("api/moderation")]
public class ModerationController : ControllerBase
{
    private readonly ModerationJobContentHandler _moderationJobContentHandler;
    private readonly GetPendingJobsHandler _pendingJobsHandler;
    private readonly GetHistoryJobsHandler _historyJobsHandler;
    public ModerationController(ModerationJobContentHandler moderationJobContentHandler,GetPendingJobsHandler pendingJobsHandler,GetHistoryJobsHandler getHistoryJobsHandler)
    {
        _moderationJobContentHandler = moderationJobContentHandler;
        _pendingJobsHandler = pendingJobsHandler;
        _historyJobsHandler = getHistoryJobsHandler;
    }
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)
      ?? User.FindFirstValue("sub")
      ?? throw new AppException(ErrorCode.AuthenticationRequired);
    private bool CanManage => User.IsInRole("ADMIN") || User.IsInRole("MANAGER");

    [HttpGet("pending-jobs")]
    [Authorize]
    public async Task<IActionResult> GetPendingJobs(
        [FromQuery] GetModerationJobsQuery query, CancellationToken cancellationToken)
    {
        var result = await _pendingJobsHandler.HandleAsync(query, CurrentUserId, CanManage, cancellationToken);
        return Ok(result.Value);
    }
    [HttpGet("history-jobs")]
    [Authorize]
    public async Task<IActionResult> GetHistoryJobs(
        [FromQuery] GetModerationJobsQuery query, CancellationToken cancellationToken)
    {
        var result = await _historyJobsHandler.HandleAsync(query, CurrentUserId, CanManage, cancellationToken);
        return Ok(result.Value);
    }

    [HttpPost("jobs/{id:long}")]
    [Authorize]
    public async Task<IActionResult> ModerateJob(long id, [FromBody] ModerationJobContentCommand command, CancellationToken cancellationToken)
    {
        var result = await _moderationJobContentHandler.HandleAsync(id, command, CurrentUserId, CanManage, cancellationToken);
        return Ok(new { Id = result.Value });
    }

}
