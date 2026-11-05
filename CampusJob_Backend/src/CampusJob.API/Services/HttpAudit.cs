using System.Security.Claims;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Logging;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace CampusJob.API.Services;

public sealed record AuditActor(string Id, string Name);

public static class HttpAudit
{
    public static AuditMetadata Metadata(HttpContext context)
    {
        var actor = context.Features.Get<AuditActor>();
        var anonymous = context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null;
        var authenticated = context.User.Identity?.IsAuthenticated == true && !anonymous;
        var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
        return new(actor?.Id ?? (authenticated ? context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub") : null),
            actor?.Name ?? (authenticated ? context.User.FindFirstValue(ClaimTypes.Email) ?? context.User.FindFirstValue("email") ?? context.User.FindFirstValue(ClaimTypes.Name) : null),
            context.Connection.RemoteIpAddress?.ToString(), context.TraceIdentifier, context.Request.Method,
            route is null ? "/api/{unmatched}" : "/" + route.TrimStart('/'), "API");
    }

    public static SystemLog? Event(HttpContext context, long? elapsed = null, Exception? exception = null)
    {
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested) return null;
        if (!context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)) return null;
        var action = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        var auth = action?.ControllerName is "Auth" or "GoogleAuth";
        var login = auth && action?.ActionName is "Login" or "Complete";
        var status = context.Response.StatusCode;
        var metadata = Metadata(context);
        string? type = null;
        var category = SystemLogCategory.Authentication;
        var level = SystemLogLevel.Information;
        string message = string.Empty;
        if (status >= 500)
        {
            type = "SYSTEM_ERROR"; category = SystemLogCategory.System; level = SystemLogLevel.Error;
            message = "Hệ thống gặp lỗi khi xử lý yêu cầu.";
        }
        else if (login)
        {
            if (status is >= 200 and < 300 && context.Features.Get<AuditActor>() is not null) { type = "LOGIN_SUCCESS"; message = "Đăng nhập thành công."; }
            else if (status >= 400)
            {
                type = status == 401 ? "LOGIN_FAILED" : "LOGIN_REJECTED";
                level = SystemLogLevel.Warning; message = "Đăng nhập không thành công.";
                metadata = metadata with { ActorId = null, ActorName = null };
            }
        }
        else if (status is 401 or 403 or 429)
        {
            type = status == 429 ? "RATE_LIMITED" : "ACCESS_DENIED"; category = SystemLogCategory.Security;
            level = SystemLogLevel.Warning; message = "Yêu cầu bị từ chối do xác thực hoặc quyền truy cập.";
        }
        else if (auth && status is >= 200 and < 300)
        {
            (type, message) = action?.ActionName switch
            {
                "Logout" or "LogoutAll" => ("USER_LOGOUT", "Đăng xuất thành công."),
                "RefreshToken" => ("TOKEN_REFRESHED", "Gia hạn phiên đăng nhập thành công."),
                "VerifyEmail" => ("EMAIL_VERIFIED", "Xác minh email thành công."),
                "ChangePassword" => ("PASSWORD_CHANGED", "Thay đổi mật khẩu thành công."),
                "ResetPassword" => ("PASSWORD_RESET", "Đặt lại mật khẩu thành công."),
                _ => ((string?)null, string.Empty)
            };
        }
        if (type is null) return null;
        var log = AuditLog.Create(type, message, new
        {
            errorCode = (exception as AppException)?.ErrorCode.Code,
            reason = exception is AppException app ? app.ErrorCode.Message : status >= 400 ? $"HTTP_{status}" : null,
            controller = action?.ControllerName, action = action?.ActionName
        }, category, level, status >= 500 ? exception : null, metadata);
        log.StatusCode = status; log.DurationMilliseconds = elapsed;
        return log;
    }
}
