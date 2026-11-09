using CampusJob.API.Services;
using CampusJob.Application.Common.Logging;

namespace CampusJob.API.Middleware;

public sealed class AuditContextMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        using var scope = AuditLog.Begin(HttpAudit.Metadata(context));
        await next(context);
    }
}
