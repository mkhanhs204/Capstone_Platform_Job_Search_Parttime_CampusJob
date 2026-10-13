using CampusJob.Application.Abstractions.ExternalServices;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Webhooks;

[ApiController]
[Route("api/webhooks/payos")]
public class PayOSWebhookController : ControllerBase
{
    private readonly IPaymentGateway _paymentGateway;
    private readonly ILogger<PayOSWebhookController> _logger;

    public PayOSWebhookController(IPaymentGateway paymentGateway, ILogger<PayOSWebhookController> logger)
    {
        _paymentGateway = paymentGateway;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> HandleWebhook([FromBody] object payload, [FromHeader(Name = "x-payos-signature")] string? signature)
    {
        _logger.LogInformation("Received PayOS webhook callback.");
        var isValid = await _paymentGateway.VerifyWebhookDataAsync(payload.ToString() ?? string.Empty, signature ?? string.Empty);
        if (!isValid)
        {
            return BadRequest(new { Message = "Invalid webhook signature" });
        }

        // Process payment verification
        return Ok(new { Success = true });
    }
}
