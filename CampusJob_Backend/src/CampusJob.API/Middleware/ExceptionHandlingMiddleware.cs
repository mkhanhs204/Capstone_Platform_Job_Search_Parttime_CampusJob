using System.Diagnostics;
using System.Net;
using System.Text.Json;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Exceptions;
using CampusJob.API.Services;
using CampusJob.Application.Abstractions.Common;

namespace CampusJob.API.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly ISystemAudit? _audit;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger, ISystemAudit? audit = null)
    {
        _next = next;
        _logger = logger;
        _audit = audit;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (InvalidApplicationTransitionException ex)
        {
            _logger.LogWarning("Invalid application transition from {PreviousStatus} to {RequestedStatus}.", ex.PreviousStatus, ex.RequestedStatus);
            await HandleExceptionAsync(context, new AppException(ErrorCode.ApplicationInvalidStateTransition));
        }
        catch (Exception ex)
        {
            if (ex is AppException appEx && appEx.ErrorCode.Type != ErrorType.Unexpected)
            {
                _logger.LogWarning("Application error {Code}: {Message}",
                    appEx.ErrorCode.Code, appEx.Message);
            }
            else
            {
                _logger.LogError(ex, "An unhandled exception occurred: {Message}", ex.Message);
            }
            await HandleExceptionAsync(context, ex);
            long? elapsed = context.Items.TryGetValue("CampusJob.RequestStartedTimestamp", out var rawStart) && rawStart is long started
                ? Math.Max(0, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds)
                : null;
            if (_audit is not null && !Equals(ex.Data["SystemAudit.Recorded"], true) && HttpAudit.Event(context, elapsed: elapsed, exception: ex) is { } log)
                await _audit.WriteAsync(log, CancellationToken.None);
        }
    }

    private static Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var statusCode = HttpStatusCode.InternalServerError;
        object response;

        switch (exception)
        {
            case ValidationException valEx:
                statusCode = HttpStatusCode.BadRequest;
                response = new
                {
                    Title = "Validation Failed",
                    Status = (int)statusCode,
                    Errors = valEx.Errors
                };
                break;

            case NotFoundException notFoundEx:
                statusCode = HttpStatusCode.NotFound;
                response = new
                {
                    Title = "Not Found",
                    Status = (int)statusCode,
                    Detail = notFoundEx.Message
                };
                break;

            case UnauthorizedAccessException unauthorizedEx:
                statusCode = HttpStatusCode.Unauthorized;
                response = new
                {
                    Title = "Unauthorized",
                    Status = (int)statusCode,
                    Detail = unauthorizedEx.Message
                };
                break;

            case DomainException domainEx:
                statusCode = HttpStatusCode.UnprocessableEntity;
                response = new
                {
                    Title = "Business Rule Violation",
                    Status = (int)statusCode,
                    Detail = domainEx.Message
                };
                break;

            case AppException appEx:
                statusCode = appEx.ErrorCode.Type switch
                {
                    ErrorType.Validation => HttpStatusCode.BadRequest,
                    ErrorType.NotFound => HttpStatusCode.NotFound,
                    ErrorType.Conflict => HttpStatusCode.Conflict,
                    ErrorType.Unauthenticated => HttpStatusCode.Unauthorized,
                    ErrorType.Forbidden => HttpStatusCode.Forbidden,
                    ErrorType.Unavailable => HttpStatusCode.ServiceUnavailable,
                    _ => HttpStatusCode.InternalServerError
                };

                response = new
                {
                    Code = appEx.ErrorCode.Code,
                    Title = "Application Error",
                    Status = (int)statusCode,
                    Detail = statusCode == HttpStatusCode.InternalServerError
                        ? "An unexpected error occurred."
                        : appEx.Message
                };
                break;

            case ForbiddenException forbiddenEx:
                statusCode = HttpStatusCode.Forbidden;
                response = new
                {
                    Title = "Forbidden",
                    Status = (int)statusCode,
                    Detail = forbiddenEx.Message
                };
                break;

            default:
                response = new
                {
                    Title = "Server Error",
                    Status = (int)statusCode,
                    Detail = "An unexpected error occurred."
                };
                break;
        }

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)statusCode;
        return context.Response.WriteAsync(JsonSerializer.Serialize(response));
    }
}
