using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Report.Commands.CreateReport;
using CampusJob.Application.Features.Report.Commands.CreationModerationAction;
using CampusJob.Application.Features.Report.Commands.UpdateReportStatus;
using CampusJob.Application.Features.Report.Commands.UploadEvidenceImage;
using CampusJob.Application.Features.Report.Queries.GetReportDetail;
using CampusJob.Application.Features.Report.Queries.GetReports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace CampusJob.API.Controllers;

[ApiController]
[Authorize]
[Route("api/reports")]
public class ReportsController : ControllerBase
{
    private readonly CreateReportHandler _createHandler;
    private readonly GetReportsHandler _listHandler;
    private readonly GetReportDetailHandler _detailHandler;
    private readonly UpdateReportStatusHandler _statusHandler;
    private readonly CreateModerationActionHandler _createModerationAction;
    public ReportsController(CreateReportHandler createReport, GetReportsHandler getReportsHandler, GetReportDetailHandler getReportDetailHandler, UpdateReportStatusHandler updateReportStatusHandler, CreateModerationActionHandler createModerationActionHandler)
    {
        _createHandler = createReport;
        _listHandler = getReportsHandler;
        _detailHandler = getReportDetailHandler;
        _statusHandler = updateReportStatusHandler;
        _createModerationAction = createModerationActionHandler;
    }
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? User.FindFirstValue("sub")
        ?? throw new AppException(ErrorCode.AuthenticationRequired);

    private bool CanManage => User.IsInRole("ADMIN") || User.IsInRole("MANAGER");

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateReportCommand command, CancellationToken cancellationToken)
    {
        var result = await _createHandler.HandleAsync(command, CurrentUserId, cancellationToken);
        return StatusCode(StatusCodes.Status201Created,new {id = result.Value});
    }

    [HttpPost("evidence-images")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(UploadReportEvidenceImageHandler.MaxFileSize + 32 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadReportEvidenceImageHandler.MaxFileSize + 32 * 1024)]
    public async Task<IActionResult> UploadEvidenceImage(
        IFormFile? file,
        [FromServices] UploadReportEvidenceImageHandler uploadHandler,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            throw new ValidationException("File", "Vui lòng chọn tệp ảnh bằng chứng hợp lệ.");

        await using var stream = file.OpenReadStream();
        var result = await uploadHandler.HandleAsync(stream, file.ContentType, file.Length, CurrentUserId, cancellationToken);
        return Ok(new { imageUrl = result.Value });
    }

    [HttpGet]
    [Authorize(Policy = "ManagerOrAdmin")]
    public async Task<IActionResult> Get([FromQuery] GetReportsQuery query, CancellationToken cancellationToken)
    {
        var result = await _listHandler.HandleAsync(query, CurrentUserId, CanManage, cancellationToken: cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("mine")]
    public async Task<IActionResult> GetMine([FromQuery] GetReportsQuery query, CancellationToken cancellationToken)
    {
        var result = await _listHandler.HandleAsync(query, CurrentUserId, CanManage, mine: true, cancellationToken: cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(long id, CancellationToken cancellationToken)
    {
        var result = await _detailHandler.HandleAsync(id, CurrentUserId, CanManage, cancellationToken);
        return Ok(result.Value);
    }

    [HttpPatch("{id:long}/status")]
    [Authorize(Roles = "MANAGER,ADMIN")]
    public async Task<IActionResult> UpdateStatus(long id, [FromBody] UpdateReportStatusCommand command,
        CancellationToken cancellationToken)
    {
        await _statusHandler.HandleAsync(id, command, CurrentUserId, CanManage, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:long}/moderation-actions")]
    [Authorize(Roles = "MANAGER,ADMIN")]
    public async Task<IActionResult> CreateModeration(long id,[FromBody] CreateModerationActionCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _createModerationAction.HandleAsync(id, command, CurrentUserId, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { id = result.Value });
    }
}
