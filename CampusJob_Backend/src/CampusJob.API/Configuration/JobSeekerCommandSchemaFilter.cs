using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace CampusJob.API.Configuration;

// Preserve required JSON fields in Swagger when binding positional commands directly.
public sealed class JobSeekerCommandSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        var requiredProperty = context.Type == typeof(UpdateSelfIntroductionCommand)
            ? "selfIntroduction"
            : context.Type == typeof(AddPortfolioLinkCommand)
                ? "url"
                : context.Type == typeof(ReorderPortfolioMediaCommand)
                    ? "orderedMediaIds"
                    : null;

        if (requiredProperty is not null)
            schema.Required.Add(requiredProperty);
    }
}
