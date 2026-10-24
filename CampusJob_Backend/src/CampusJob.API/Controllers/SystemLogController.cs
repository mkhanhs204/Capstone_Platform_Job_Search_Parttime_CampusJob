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
        [FromQuery] GetSystemLogsQuery query,
        CancellationToken cancellationToken)
        {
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
