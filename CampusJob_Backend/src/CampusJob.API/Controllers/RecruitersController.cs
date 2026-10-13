using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RecruitersController : ControllerBase
{
    [HttpGet("{id}/profile")]
    public IActionResult GetProfile(string id)
    {
        return Ok(new { Id = id, Message = "Recruiter profile placeholder" });
    }

    [HttpGet("{id}/quota")]
    public IActionResult GetQuota(string id)
    {
        return Ok(new { Id = id, Message = "Recruiter quota placeholder" });
    }
}
