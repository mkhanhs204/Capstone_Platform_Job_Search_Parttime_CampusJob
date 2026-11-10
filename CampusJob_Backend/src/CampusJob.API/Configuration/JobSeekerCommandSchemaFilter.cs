using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileSkills;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileVisibility;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.CreateWorkExperience;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.UpdateWorkExperience;
using CampusJob.Domain.Entities;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace CampusJob.API.Configuration;

// Preserve required JSON fields in Swagger when binding positional commands directly.
public sealed class JobSeekerCommandSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type == typeof(CreateWorkExperienceCommand) || context.Type == typeof(UpdateWorkExperienceCommand))
        {
            foreach (var field in new[] { "role", "organization", "employmentType", "startDate", "isCurrent" })
            {
                schema.Required.Add(field);
                if (schema.Properties.TryGetValue(field, out var property)) property.Nullable = false;
            }
            if (context.Type == typeof(UpdateWorkExperienceCommand)) schema.Required.Add("version");
            schema.Properties["role"].MaxLength = JobSeekerWorkExperience.RoleMaxLength;
            schema.Properties["organization"].MaxLength = JobSeekerWorkExperience.OrganizationMaxLength;
            schema.Properties["recurringShift"].MaxLength = JobSeekerWorkExperience.RecurringShiftMaxLength;
            schema.Properties["description"].MaxLength = JobSeekerWorkExperience.DescriptionMaxLength;
        }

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
