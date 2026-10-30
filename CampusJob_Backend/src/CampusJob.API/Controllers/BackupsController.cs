using CampusJob.Application.Features.BackupAndRestore.DTOs;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupsDetail;
using CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupsHistory;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupSummary;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/admin/backups")]
[Authorize(Policy = "AdminOnly")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class BackupsController(
    GetBackupsHandler listHandler,
    GetBackupDetailHandler detailHandler,
    CreateBackupHandler createHandler,
    GetBackupSummaryHandler summaryHandler) : ControllerBase
{
    [HttpGet("summary")]
    [ProducesResponseType(typeof(BackupSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BackupSummaryDto>> GetSummary(CancellationToken cancellationToken)
        => Ok((await summaryHandler.HandleAsync(cancellationToken)).Value);

    [HttpPost]
    [ProducesResponseType(typeof(CreateBackupResponseDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<CreateBackupResponseDto>> Create(
        [FromBody] CreateBackupCommand command,
        CancellationToken cancellationToken)
    {
        var result = await createHandler.HandleAsync(command, cancellationToken);
        return AcceptedAtAction(nameof(GetDetail), new { id = result.Value },
            new CreateBackupResponseDto(result.Value, "QUEUED"));
    }

    [HttpGet]
    [ProducesResponseType(typeof(HistoryPageDto<BackupHistoryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<HistoryPageDto<BackupHistoryDto>>> GetList(
        [FromQuery] GetBackupsQuery query,
        CancellationToken cancellationToken)
    {
        var result = await listHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("{id:long}")]
    [ProducesResponseType(typeof(BackupHistoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BackupHistoryDto>> GetDetail(
        long id,
        CancellationToken cancellationToken)
    {
        var result = await detailHandler.HandleAsync(id, cancellationToken);
        return Ok(result.Value);
    }
}
