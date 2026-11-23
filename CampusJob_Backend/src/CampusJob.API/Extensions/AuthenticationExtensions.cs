using CampusJob.Application.Abstractions.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Text;

namespace CampusJob.API.Extensions;

public static class AuthenticationExtensions
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwtSecret = configuration["Jwt:SecretKey"] ?? "your-jwt-secret-key-at-least-32-chars";
        var issuer = configuration["Jwt:Issuer"] ?? "CampusJob.API";
        var audience = configuration["Jwt:Audience"] ?? "CampusJob.Client";
        var key = Encoding.UTF8.GetBytes(jwtSecret);

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.RequireHttpsMetadata = false;
            options.SaveToken = true;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(key),
                ValidateIssuer = true,
                ValidIssuer = issuer,
                ValidateAudience = true,
                ValidAudience = audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30)
            };

            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    var accessToken = context.Request.Query["access_token"];
                    var path = context.HttpContext.Request.Path;
                    if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                    {
                        context.Token = accessToken;
                    }
                    return Task.CompletedTask;
                },
                OnTokenValidated = async context =>
                {
                    var principal = context.Principal;
                    var userId = principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal?.FindFirstValue("sub");
                    var sessionId = principal?.FindFirstValue("sid");
                    var avClaim = principal?.FindFirstValue("av");

                    if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(userId))
                    {
                        context.Fail("Missing required session or subject claim.");
                        return;
                    }

                    if (!long.TryParse(avClaim, out var tokenAuthVersion))
                    {
                        context.Fail("Invalid auth_version claim.");
                        return;
                    }

                    var sessionService = context.HttpContext.RequestServices.GetRequiredService<IAuthSessionService>();
                    var isValid = await sessionService.ValidateRequestSessionAsync(
                        sessionId,
                        userId,
                        tokenAuthVersion,
                        context.HttpContext.RequestAborted);

                    if (!isValid)
                    {
                        context.Fail("Session has been revoked or expired.");
                    }
                }
            };
        });

        return services;
    }
}