using CampusJob.Application.Abstractions.Security;
using CampusJob.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace CampusJob.Infrastructure.Security;

public class TokenService : ITokenService
{

    private readonly string _secretKey;
    private readonly string _pepper;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly int _expiryMinutes;

    public int AccessTokenExpirySeconds => _expiryMinutes * 60;

    public TokenService(IConfiguration configuration)
    {
        _secretKey = configuration["Jwt:SecretKey"] ?? "your-jwt-secret-key-at-least-32-chars";
        _pepper = configuration["Jwt:RefreshTokenPepper"] ?? _secretKey;
        _issuer = configuration["Jwt:Issuer"] ?? "CampusJob.API";
        _audience = configuration["Jwt:Audience"] ?? "CampusJob.Client";
        _expiryMinutes = 15; // access token 15 phút
    }
    public string GenerateAccessToken(User user, string roleName, string sessionId, long authVersion)
    {
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secretKey));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var nowUtc = DateTime.UtcNow;
        var claims = new Dictionary<string, object>
        {
            [JwtRegisteredClaimNames.Sub] = user.Id,
            [ClaimTypes.NameIdentifier] = user.Id,
            [JwtRegisteredClaimNames.Email] = user.Email,
            [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N"),
            ["sid"] = sessionId,
            ["av"] = authVersion.ToString(),
            ["role"] = roleName,
            [ClaimTypes.Role] = roleName
        };

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _issuer,
            Audience = _audience,
            Claims = claims,
            NotBefore = nowUtc,
            IssuedAt = nowUtc,
            Expires = nowUtc.AddMinutes(_expiryMinutes),
            SigningCredentials = credentials
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    public GeneratedRefreshToken GeneratedRefreshToken(string? existingSessionId = null, DateTime? existingAbsoluteExpiryUtc = null)
    {
        var sessionId = existingSessionId ?? Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

        var secret = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

        var rawToken = $"{sessionId}.{secret}";

        var tokenHash = ComputeHmacSha256(rawToken);

        var expiresAtUtc = existingAbsoluteExpiryUtc ?? DateTime.UtcNow.AddDays(7);

        return new GeneratedRefreshToken(sessionId, rawToken, tokenHash, expiresAtUtc);
    }

    protected string ComputeHmacSha256(string input)
    {
        var keyBytes = Encoding.UTF8.GetBytes(_pepper);
        var inputBytes = Encoding.UTF8.GetBytes(input);
        return Convert.ToHexString(HMACSHA256.HashData(keyBytes, inputBytes)).ToLowerInvariant();
    }

    public bool TryParseRefreshToken(string rawRefreshToken, out string sessionId, out string tokenHash)
    {
        sessionId = string.Empty;
        tokenHash = string.Empty;

        if (string.IsNullOrWhiteSpace(rawRefreshToken))
            return false;

        var parts = rawRefreshToken.Trim().Split('.', 2);
        if (parts.Length != 2 || string.IsNullOrWhiteSpace(parts[0]) || string.IsNullOrWhiteSpace(parts[1]))
            return false;

        sessionId = parts[0];
        tokenHash = ComputeHmacSha256(rawRefreshToken.Trim());
        return true;
    }


}