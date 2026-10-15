using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class NotificationsController : ControllerBase
{
    [HttpGet]
    public IActionResult GetNotifications([FromQuery] string userId)
    {
        return Ok(new { Items = Array.Empty<object>() });
    }

    [HttpPost("{id:long}/mark-read")]
    public IActionResult MarkAsRead(long id)
    {
        return Ok(new { Id = id, IsRead = true });
    }
}
