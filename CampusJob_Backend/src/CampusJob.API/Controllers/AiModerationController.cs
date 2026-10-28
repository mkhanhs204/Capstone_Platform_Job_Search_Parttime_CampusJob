using System.Security.Claims;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers
{
    [ApiController]
    [Route("api/dev/ai-moderation")]
    [Authorize(Policy = "ManagerOrAdmin")]
    public class AiModerationController(
        AnalyzeContentHandler handler,
        IWebHostEnvironment environment) : ControllerBase
    {
        private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? throw new AppException(ErrorCode.AuthenticationRequired);

        private bool CanManage => User.IsInRole("MANAGER") || User.IsInRole("ADMIN");

        [HttpPost]
        public async Task<IActionResult> Analyze(
            [FromBody] AnalyzeContentCommand command,
            CancellationToken cancellationToken)
        {
            if (!environment.IsDevelopment())
                return NotFound();

            var result = await handler.HandleAsync(
                command, CurrentUserId, CanManage, cancellationToken);
            var analysis = result.Value;

            return Ok(new
            {
                status = analysis.Status.ToString(),
                analysis.Findings,
                analysis.Summary
            });
        }
    }
}
