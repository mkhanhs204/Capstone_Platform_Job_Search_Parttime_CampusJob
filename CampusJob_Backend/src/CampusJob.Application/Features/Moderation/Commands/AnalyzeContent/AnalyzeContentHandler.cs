using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Application.Features.Moderation.DTOs;

namespace CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;

public sealed class AnalyzeContentHandler(
    IAIClient aiClient,
    AnalyzeContentCommandValidator validator)
{
    public async Task<Result<AiModerationResult>> HandleAsync(
        AnalyzeContentCommand command,
        string currentUserId,
        bool canManage,
        CancellationToken cancellationToken = default)
    {
        AuthenticationRules.RequireUser(currentUserId);
        if (!canManage)
            throw new AppException(ErrorCode.ModerationForbidden);

        var (contentType, text) = validator.Validate(command);
        var analysis = await aiClient.ModerateContentAsync(contentType, text, cancellationToken);

        return Result<AiModerationResult>.Success(analysis);
    }
}
