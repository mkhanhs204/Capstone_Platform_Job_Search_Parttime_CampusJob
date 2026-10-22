using CampusJob.Application.Features.SystemLog.DTOs;
using CampusJob.Application.Features.SystemLog.Query.GetSystemLogDetail;
using CampusJob.Application.Features.SystemLog.Query.GetSystemLogs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers
{
    [ApiController]
    [Route("api/admin/system-logs")]
    [Authorize(Roles = "ADMIN")]
    public class SystemLogController(GetSystemLogsHandler handler , GetSystemLogDetailHandler detailHandler):ControllerBase
    {
        [HttpGet]
        public async Task<IActionResult> GetList(
        [FromQuery] GetSystemLogsRequest request,
        CancellationToken cancellationToken)
        {
            var query = new GetSystemLogsQuery
            {
                Search = request.Search?.Trim(),
                EventType = request.EventType?.Trim(),
                Category = request.Category,
                Level = request.Level,
                FromUtc = request.FromUtc,
                ToUtcExclusive = request.ToUtc,
                AfterId = request.AfterId,
                Limit = request.Limit
            };

            var result = await handler.HandleAsync(
                query, cancellationToken);
            return Ok(result.Value);
        }
        [HttpGet("{id:long}")]
        public async Task<IActionResult> GetDetail( long id,CancellationToken cancellationToken)
        {
            var result = await detailHandler.HandleAsync( id,cancellationToken);
            return Ok(result.Value);
        }
    }
}
