using CampusJob.API.Filters;
using CampusJob.Application.Features.SystemLog.Query.GetSystemLogReport;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/admin/system-reports")]
[Authorize(Policy = "AdminOnly")]
[AnalyticsQueryValidation]
public sealed class SystemReportsController(
    GetSystemLogReportHandler systemLogReportHandler) : ControllerBase
{
    [HttpGet("system-logs")]
    public async Task<IActionResult> GetSystemLogReport(
        [FromQuery] GetSystemLogReportQuery query,
        CancellationToken cancellationToken)
    {
        var result = await systemLogReportHandler.HandleAsync(
            query, cancellationToken);

        return Ok(result.Value);
    }
}
