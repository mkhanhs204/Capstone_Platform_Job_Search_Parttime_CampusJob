using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Application.Features.Analytics.Queries.GetManagerDashboard;
using CampusJob.Application.Features.Analytics.Queries.GetSystemAdminDashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CampusJob.API.Filters;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/dashboards")]
[Authorize]
[AnalyticsQueryValidation]
public sealed class DashboardsController(GetManagerDashboardHandler managerDashboard,
    GetSystemAdminDashboardHandler systemAdminDashboard) : ControllerBase
{
    [HttpGet("manager")]
    [Authorize(Policy = "ManagerOrAdmin")]
    public async Task<ActionResult<ManagerDashboardDto>> GetManagerDashboard(
        [FromQuery] GetManagerDashboardQuery query, CancellationToken cancellationToken) =>
        Ok((await managerDashboard.HandleAsync(query, cancellationToken)).Value);

    [HttpGet("system-admin")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<ActionResult<SystemAdminDashboardDto>> GetSystemAdminDashboard(
        [FromQuery] GetSystemAdminDashboardQuery query, CancellationToken cancellationToken) =>
        Ok((await systemAdminDashboard.HandleAsync(query, cancellationToken)).Value);
}
