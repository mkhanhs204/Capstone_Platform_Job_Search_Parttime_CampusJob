using CampusJob.Application.Features.BackupAndRestore.DTOs;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupsDetail;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupsHistory;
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
    GetBackupDetailHandler detailHandler) : ControllerBase
{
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
