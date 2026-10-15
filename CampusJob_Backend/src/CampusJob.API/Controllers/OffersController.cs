using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OffersController : ControllerBase
{
    [HttpPost]
    public IActionResult CreateOffer([FromBody] object request)
    {
        return Ok(new { Message = "Offer created placeholder" });
    }

    [HttpPost("{id:long}/accept")]
    public IActionResult AcceptOffer(long id)
    {
        return Ok(new { Id = id, Status = "Accepted" });
    }

    [HttpPost("{id:long}/reject")]
    public IActionResult RejectOffer(long id)
    {
        return Ok(new { Id = id, Status = "Rejected" });
    }
}
