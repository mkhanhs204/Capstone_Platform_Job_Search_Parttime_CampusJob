using System.Threading.RateLimiting;
using CampusJob.API.Configuration;
using CampusJob.Application;
using CampusJob.Application.Features.Packages.Commands.PurchasePackage;
using CampusJob.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;

namespace CampusJob.API.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCampusJobServices(this IServiceCollection services, IConfiguration configuration)
    {
        // Add Application Layer Services
        services.AddApplication();

        // Add Infrastructure Layer Services
        services.AddInfrastructure(configuration);

        // Add API Layer Services (CORS, JWT, SignalR, Authorization, RateLimiting)
        services.AddCustomCors(configuration);
        services.AddJwtAuthentication(configuration);
        services.AddCustomAuthorization();
        services.AddCustomSignalR();
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("MapDiscovery", httpContext =>
            {
                var ipKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "local";
                return RateLimitPartition.GetFixedWindowLimiter(ipKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 120,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });
            options.AddPolicy("JourneyEvaluate", httpContext =>
            {
                var ipKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "local";
                return RateLimitPartition.GetFixedWindowLimiter(ipKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 60,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });
            // Kiểm tra cả tuần có thể gọi tới 21 lượt dự báo giao thông.
            options.AddPolicy("JourneyWeeklyCheck", httpContext =>
            {
                var ipKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "local";
                return RateLimitPartition.GetFixedWindowLimiter(ipKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 5,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });
            // Mỗi lần xem đường đi tốn lượt dự báo giao thông nên giới hạn chặt hơn đánh giá cơ bản.
            options.AddPolicy("JourneyRoutePlan", httpContext =>
            {
                var ipKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "local";
                return RateLimitPartition.GetFixedWindowLimiter(ipKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 20,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });
        });

        // Địa chỉ web công khai, dùng làm trang quay về mặc định sau khi thanh toán
        var webBaseUrl = configuration["App:WebBaseUrl"];
        services.AddSingleton(string.IsNullOrWhiteSpace(webBaseUrl)
            ? new PaymentRedirectOptions()
            : new PaymentRedirectOptions { WebBaseUrl = webBaseUrl.Trim() });

        // Chỉ kiểm tra tiến trình API còn phản hồi, không phụ thuộc MySQL/Redis
        services.AddHealthChecks();

        // Current User & HttpContext
        services.AddHttpContextAccessor();
        services.AddScoped<CampusJob.Application.Abstractions.Common.ICurrentUser, CampusJob.API.Services.CurrentUser>();

        return services;
    }
}
