using System.Security.Claims;
using CampusJob.Domain.Entities;

namespace CampusJob.Infrastructure.Security;

public class TokenService
{
    public string GenerateAccessToken(User user)
    {
        // Placeholder for JWT generation
        return $"sample-jwt-token-for-{user.Email}";
    }

    public string GenerateRefreshToken()
    {
        return Guid.NewGuid().ToString("N");
    }
}
