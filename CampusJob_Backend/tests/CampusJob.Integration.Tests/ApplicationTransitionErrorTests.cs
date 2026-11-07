using System.Text.Json;
using CampusJob.API.Middleware;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Integration.Tests;

public class ApplicationTransitionErrorTests
{
    [Fact]
    public async Task ExistingCallerDomainFailure_UsesApplication409Contract()
    {
        var context = new DefaultHttpContext();
        await using var body = new MemoryStream();
        context.Response.Body = body;
        var middleware = new ExceptionHandlingMiddleware(_ => throw new InvalidApplicationTransitionException(ApplicationStatus.Pending, ApplicationStatus.Completed),
            NullLogger<ExceptionHandlingMiddleware>.Instance);
        await middleware.InvokeAsync(context);
        Assert.Equal(409, context.Response.StatusCode);
        body.Position = 0;
        using var json = await JsonDocument.ParseAsync(body);
        Assert.Equal(ErrorCode.ApplicationInvalidStateTransition.Code, json.RootElement.GetProperty("Code").GetInt32());
        Assert.Equal(ErrorCode.ApplicationInvalidStateTransition.Message, json.RootElement.GetProperty("Detail").GetString());
    }

    [Fact]
    public async Task OtherDomainFailures_KeepExisting422Contract()
    {
        var context = new DefaultHttpContext();
        await using var body = new MemoryStream();
        context.Response.Body = body;
        var middleware = new ExceptionHandlingMiddleware(_ => throw new DomainException("Other business rule."),
            NullLogger<ExceptionHandlingMiddleware>.Instance);
        await middleware.InvokeAsync(context);
        Assert.Equal(422, context.Response.StatusCode);
    }
}
