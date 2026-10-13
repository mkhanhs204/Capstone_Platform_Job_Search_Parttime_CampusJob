using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class JobsController : ControllerBase
{
    [HttpGet]
    public IActionResult GetJobs([FromQuery] string? category, [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        return Ok(new { Page = page, PageSize = pageSize, Items = Array.Empty<object>() });
    }

    [HttpGet("{id:guid}")]
    public IActionResult GetJob(Guid id)
    {
        return Ok(new { Id = id, Title = "Sample Job" });
    }

    [HttpPost]
    public IActionResult CreateJob([FromBody] object request)
    {
        return Created("", new { Message = "Job created placeholder" });
    }
}
