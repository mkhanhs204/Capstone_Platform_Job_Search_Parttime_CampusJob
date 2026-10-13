using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ModerationController : ControllerBase
{
    [HttpGet("pending-jobs")]
    public IActionResult GetPendingJobs()
    {
        return Ok(new { Items = Array.Empty<object>() });
    }

    [HttpPost("jobs/{id:guid}/approve")]
    public IActionResult ApproveJob(Guid id)
    {
        return Ok(new { Id = id, Status = "Approved" });
    }

    [HttpPost("jobs/{id:guid}/reject")]
    public IActionResult RejectJob(Guid id, [FromBody] object reason)
    {
        return Ok(new { Id = id, Status = "Rejected" });
    }
}
