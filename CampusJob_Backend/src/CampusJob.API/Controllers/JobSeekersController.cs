using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/job-seekers")]
public class JobSeekersController : ControllerBase
{
    [HttpGet("{id}/profile")]
    public IActionResult GetProfile(string id)
    {
        return Ok(new { Id = id, Message = "JobSeeker profile placeholder" });
    }

    [HttpPut("{id}/profile")]
    public IActionResult UpdateProfile(string id)
    {
        return Ok(new { Id = id, Message = "JobSeeker profile updated" });
    }

    [HttpGet("{id}/schedule")]
    public IActionResult GetSchedule(string id)
    {
        return Ok(new { Id = id, Message = "JobSeeker schedule placeholder" });
    }
}
