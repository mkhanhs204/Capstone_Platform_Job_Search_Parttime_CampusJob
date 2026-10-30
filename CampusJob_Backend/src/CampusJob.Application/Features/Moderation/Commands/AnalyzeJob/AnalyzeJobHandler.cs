using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Application.Features.Moderation.DTOs;
using System.Text.Json;

namespace CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;

public sealed class AnalyzeJobHandler(
    IAIClient aiClient,
    AnalyzeJobValidator validator)
{
    public async Task<Result<AiModerationResult>> HandleAsync(
        AnalyzeJobCommand command,
        string currentUserId,
        CancellationToken cancellationToken = default)
    {
        AuthenticationRules.RequireUser(currentUserId);

        validator.Validate(command);

        var text = JsonSerializer.Serialize(new
        {
            title = command.Title,
            description = command.Description,
            requirements = command.Requirements,
            address = command.Address,
            salary = command.Salary,
            candidateCriteria = command.CandidateCriteria.Select(criterion => new
            {
                criterionName = criterion.CriterionName,
                criterionValue = criterion.CriterionValue,
                isRequired = criterion.IsRequired
            })
        });

        AiModerationResult analysis;

        try
        {
            analysis = await aiClient.ModerateContentAsync(
                "JOB", text, cancellationToken);
        }
        catch (Exception ex) when (
            ex is HttpRequestException
                or InvalidDataException
                or JsonException)
        {
            throw new AppException(ErrorCode.AiModerationUnavailable);
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            throw new AppException(ErrorCode.AiModerationUnavailable);
        }

        return Result<AiModerationResult>.Success(analysis);
    }
}
