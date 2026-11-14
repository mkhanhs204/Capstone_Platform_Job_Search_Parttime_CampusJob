using CampusJob.API.Controllers;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.Swagger;

namespace CampusJob.Integration.Tests;

public sealed class ModerationOpenApiContractTests
{
    [Fact]
    public async Task Swagger_UsesApplicationCommandsAndPreservesQueryParameters()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(CommunityPostsController).Assembly);
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        await using var app = builder.Build();
        app.MapControllers();

        var document = app.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

        var createPost = document.Paths["/api/community/posts"].Operations[OperationType.Post];
        var updatePost = document.Paths["/api/community/posts/{id}"].Operations[OperationType.Put];
        Assert.Equal("CreatePostCommand", createPost.RequestBody.Content["application/json"].Schema.Reference.Id);
        Assert.Equal("UpdatePostCommand", updatePost.RequestBody.Content["application/json"].Schema.Reference.Id);
        foreach (var schemaName in new[] { "CreatePostCommand", "UpdatePostCommand" })
            Assert.Equal(new[] { "content", "type" }, document.Components.Schemas[schemaName].Properties.Keys.Order());

        var logs = document.Paths["/api/admin/system-logs"].Operations[OperationType.Get];
        Assert.Equal(new[] { "afterid", "category", "eventtype", "fromutc", "level", "limit", "pagenumber", "pagesize", "search", "sortdir", "toutc" },
            logs.Parameters.Select(parameter => parameter.Name.ToLowerInvariant()).Order());
        Assert.All(logs.Parameters, parameter => Assert.Equal(ParameterLocation.Query, parameter.In));
        var report = document.Paths["/api/admin/system-reports/system-logs"].Operations[OperationType.Get];
        Assert.Equal(new[] { "fromdate", "todate" },
            report.Parameters.Select(parameter => parameter.Name.ToLowerInvariant()).Order());

        foreach (var removedSchema in new[]
                 { "CreatePostRequest", "UpdatePostRequest", "GetSystemLogsRequest", "GetSystemLogReportRequest" })
            Assert.DoesNotContain(removedSchema, document.Components.Schemas.Keys);
    }
}
