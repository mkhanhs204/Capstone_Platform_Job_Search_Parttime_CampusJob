using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileSkills;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileVisibility;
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
                    : context.Type == typeof(UpdateProfileSkillsCommand)
                        ? "skills"
                        : context.Type == typeof(UpdateProfileSkillItem)
                            ? "skillId"
                            : null;

        if (context.Type == typeof(UpdateProfileVisibilityCommand))
            requiredProperty = "profileVisibility";

        if (requiredProperty is not null)
            schema.Required.Add(requiredProperty);

        if (context.Type == typeof(UpdateProfileSkillsCommand) && schema.Properties.TryGetValue("skills", out var skills))
            skills.Nullable = false;

        if (context.Type == typeof(UpdateProfileVisibilityCommand) && schema.Properties.TryGetValue("profileVisibility", out var visibility))
            visibility.Nullable = false;
    }
}
