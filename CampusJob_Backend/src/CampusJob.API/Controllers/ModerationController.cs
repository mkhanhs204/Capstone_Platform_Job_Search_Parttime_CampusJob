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

    [HttpPost("jobs/{id:long}/approve")]
    public IActionResult ApproveJob(long id)
    {
        return Ok(new { Id = id, Status = "Approved" });
    }

    [HttpPost("jobs/{id:long}/reject")]
    public IActionResult RejectJob(long id, [FromBody] object reason)
    {
        return Ok(new { Id = id, Status = "Rejected" });
    }
}
