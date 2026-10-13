using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class NotificationsController : ControllerBase
{
    [HttpGet]
    public IActionResult GetNotifications([FromQuery] Guid userId)
    {
        return Ok(new { Items = Array.Empty<object>() });
    }

    [HttpPost("{id:guid}/mark-read")]
    public IActionResult MarkAsRead(Guid id)
    {
        return Ok(new { Id = id, IsRead = true });
    }
}
