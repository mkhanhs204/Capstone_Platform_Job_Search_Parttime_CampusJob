using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RecruitersController : ControllerBase
{
    [HttpGet("{id:guid}/profile")]
    public IActionResult GetProfile(Guid id)
    {
        return Ok(new { Id = id, Message = "Recruiter profile placeholder" });
    }

    [HttpGet("{id:guid}/quota")]
    public IActionResult GetQuota(Guid id)
    {
        return Ok(new { Id = id, Message = "Recruiter quota placeholder" });
    }
}
