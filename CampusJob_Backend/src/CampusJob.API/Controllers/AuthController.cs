using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    [HttpPost("login")]
    public IActionResult Login()
    {
        return Ok(new { Message = "Login endpoint placeholder" });
    }

    [HttpPost("register")]
    public IActionResult Register()
    {
        return Ok(new { Message = "Register endpoint placeholder" });
    }

    [HttpPost("refresh-token")]
    public IActionResult RefreshToken()
    {
        return Ok(new { Message = "Refresh token endpoint placeholder" });
    }
}
