using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.AIModerationPolicies.Commands.CreateAIModerationPolicy;
using CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicy;
using CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicyStatus;
using CampusJob.Application.Features.AIModerationPolicies.DTOs;
using CampusJob.Application.Features.AIModerationPolicies.Queries.GetAIModerationPolicies;
using CampusJob.Application.Features.AIModerationPolicies.Queries.GetAIModerationSummary;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/admin/ai-moderation-policies")]
[Authorize(Roles = "ADMIN")]
public class AIModerationPoliciesController : ControllerBase
{
    private readonly GetAIModerationPoliciesHandler _getPoliciesHandler;
    private readonly CreateAIModerationPolicyHandler _createPolicyHandler;
    private readonly UpdateAIModerationPolicyHandler _updatePolicyHandler;
    private readonly UpdateAIModerationPolicyStatusHandler _updateStatusHandler;
    private readonly GetAIModerationSummaryHandler _summaryHandler;

    public AIModerationPoliciesController(
        GetAIModerationPoliciesHandler getPoliciesHandler,
        CreateAIModerationPolicyHandler createPolicyHandler,
        UpdateAIModerationPolicyHandler updatePolicyHandler,
        UpdateAIModerationPolicyStatusHandler updateStatusHandler,
        GetAIModerationSummaryHandler summaryHandler)
    {
        _getPoliciesHandler = getPoliciesHandler;
        _createPolicyHandler = createPolicyHandler;
        _updatePolicyHandler = updatePolicyHandler;
        _updateStatusHandler = updateStatusHandler;
        _summaryHandler = summaryHandler;
    }

    [HttpGet]
    public async Task<ActionResult<PaginatedResult<AIModerationPolicyDto>>> GetPolicies(
        [FromQuery] GetAIModerationPoliciesQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _getPoliciesHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("summary")]
    public async Task<ActionResult<AIModerationSummaryDto>> GetSummary(CancellationToken cancellationToken)
        => Ok((await _summaryHandler.HandleAsync(cancellationToken)).Value);

    [HttpPost]
    public async Task<IActionResult> CreatePolicy(
        [FromBody] CreateAIModerationPolicyCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _createPolicyHandler.HandleAsync(command, cancellationToken);

        return StatusCode(StatusCodes.Status201Created, new
        {
            Id = result.Value,
            Message = "AI moderation policy created successfully."
        });
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> UpdatePolicy(
        [FromRoute] long id,
        [FromBody] UpdateAIModerationPolicyCommand command,
        CancellationToken cancellationToken)
    {
        command = command with { Id = id };
        await _updatePolicyHandler.HandleAsync(command, cancellationToken);

        return Ok(new
        {
            Id = id,
            Message = "AI moderation policy updated successfully."
        });
    }

    [HttpPatch("{id:long}/status")]
    public async Task<IActionResult> UpdatePolicyStatus(
        [FromRoute] long id,
        [FromBody] UpdateAIModerationPolicyStatusCommand command,
        CancellationToken cancellationToken)
    {
        command = command with { Id = id };
        await _updateStatusHandler.HandleAsync(command, cancellationToken);

        return Ok(new
        {
            Id = id,
            IsActive = command.IsActive!.Value,
            Message = "AI moderation policy status updated successfully."
        });
    }
}
