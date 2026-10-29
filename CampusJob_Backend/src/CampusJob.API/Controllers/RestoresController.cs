using CampusJob.Application.Features.BackupAndRestore.DTOs;
using CampusJob.Application.Features.BackupAndRestore.Commands.CreateRestore;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetRestoreDetail;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetRestoresHistory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/admin/restores")]
[Authorize(Policy = "AdminOnly")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class RestoresController(
    GetRestoreHandler listHandler,
    GetRestoreDetailHandler detailHandler,
    CreateRestoreHandler createHandler) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(CreateRestoreResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<CreateRestoreResponse>> Create(
        [FromBody] CreateRestoreCommand command,
        CancellationToken cancellationToken)
    {
        var result = await createHandler.HandleAsync(command, cancellationToken);
        return AcceptedAtAction(nameof(GetDetail),
            new { id = result.Value!.RestoreId }, result.Value);
    }

    [HttpGet]
    [ProducesResponseType(typeof(HistoryPageDto<RestoreHistoryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<HistoryPageDto<RestoreHistoryDto>>> GetList(
        [FromQuery] GetRestoresQuery query,
        CancellationToken cancellationToken)
    {
        var result = await listHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("{id:long}")]
    [ProducesResponseType(typeof(RestoreHistoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RestoreHistoryDto>> GetDetail(
        long id,
        CancellationToken cancellationToken)
    {
        var result = await detailHandler.HandleAsync(id, cancellationToken);
        return Ok(result.Value);
    }
}
