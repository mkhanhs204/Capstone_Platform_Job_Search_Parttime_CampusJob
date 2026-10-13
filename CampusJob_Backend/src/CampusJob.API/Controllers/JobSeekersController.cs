using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/job-seekers")]
public class JobSeekersController : ControllerBase
{
    [HttpGet("{id:guid}/profile")]
    public IActionResult GetProfile(Guid id)
    {
        return Ok(new { Id = id, Message = "JobSeeker profile placeholder" });
    }

    [HttpPut("{id:guid}/profile")]
    public IActionResult UpdateProfile(Guid id)
    {
        return Ok(new { Id = id, Message = "JobSeeker profile updated" });
    }

    [HttpGet("{id:guid}/schedule")]
    public IActionResult GetSchedule(Guid id)
    {
        return Ok(new { Id = id, Message = "JobSeeker schedule placeholder" });
    }
}
