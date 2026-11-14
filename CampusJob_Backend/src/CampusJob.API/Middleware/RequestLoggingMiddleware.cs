using System.Diagnostics;
using CampusJob.API.Services;
using CampusJob.Application.Abstractions.Common;

namespace CampusJob.API.Middleware;

public class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;
    private readonly ISystemAudit? _audit;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger, ISystemAudit? audit = null)
    {
        _next = next;
        _logger = logger;
        _audit = audit;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        context.Items["CampusJob.RequestStartedTimestamp"] = Stopwatch.GetTimestamp();
        var stopwatch = Stopwatch.StartNew();
        _logger.LogInformation("HTTP {Method} {Path} received.", context.Request.Method, context.Request.Path);

        await _next(context);

        stopwatch.Stop();
        _logger.LogInformation("HTTP {Method} {Path} responded with {StatusCode} in {ElapsedMilliseconds}ms.",
            context.Request.Method, context.Request.Path, context.Response.StatusCode, stopwatch.ElapsedMilliseconds);
        if (_audit is not null && HttpAudit.Event(context, stopwatch.ElapsedMilliseconds) is { } log)
            await _audit.WriteAsync(log, CancellationToken.None);
    }
}
