using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ShiftsController : ControllerBase
{
    [HttpGet]
    public IActionResult GetShifts([FromQuery] DateOnly? date)
    {
        return Ok(new { Date = date, Items = Array.Empty<object>() });
    }

    [HttpGet("{id:long}")]
    public IActionResult GetShift(long id)
    {
        return Ok(new { Id = id, Message = "Shift detail placeholder" });
    }
}
