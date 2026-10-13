using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PaymentsController : ControllerBase
{
    [HttpPost("create-checkout")]
    public IActionResult CreateCheckoutSession([FromBody] object request)
    {
        return Ok(new { CheckoutUrl = "https://pay.payos.vn/web/example" });
    }

    [HttpGet("{id:guid}/status")]
    public IActionResult GetPaymentStatus(Guid id)
    {
        return Ok(new { Id = id, Status = "Success" });
    }
}
