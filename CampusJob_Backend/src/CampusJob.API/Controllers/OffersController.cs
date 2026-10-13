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

    [HttpPost("{id:guid}/accept")]
    public IActionResult AcceptOffer(Guid id)
    {
        return Ok(new { Id = id, Status = "Accepted" });
    }

    [HttpPost("{id:guid}/reject")]
    public IActionResult RejectOffer(Guid id)
    {
        return Ok(new { Id = id, Status = "Rejected" });
    }
}
