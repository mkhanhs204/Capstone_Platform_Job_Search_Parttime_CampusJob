using CampusJob.API.Filters;
using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Application.Features.Analytics.Queries.GetAdminReport;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/admin/reports")]
[Authorize(Roles = "ADMIN")]
[AnalyticsQueryValidation]
public sealed class AdminReportsController(GetAdminReportHandler handler) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AdminReportDto>> Get([FromQuery] GetAdminReportQuery query, CancellationToken cancellationToken)
        => Ok((await handler.HandleAsync(query, cancellationToken)).Value);
}
