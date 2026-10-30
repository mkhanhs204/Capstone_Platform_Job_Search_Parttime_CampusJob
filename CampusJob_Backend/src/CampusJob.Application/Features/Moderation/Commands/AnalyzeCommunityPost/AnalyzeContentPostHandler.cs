using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Moderation.Commands.AnalyzeCommunityPost
{
    public class AnalyzeContentPostHandler(IAIClient aiClient)
    {
        public async Task HandleAsync(PostType type, string content, CancellationToken cancellationToken = default)
        {
            var input = JsonSerializer.Serialize(new
            {
                postType = type.ToString(),
                content
            });

            AiModerationResult analysis;
            try
            {
                analysis = await aiClient.ModerateContentAsync("POST", input, cancellationToken);
            }
            catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or JsonException)
            {
                throw new AppException(ErrorCode.AiModerationUnavailable);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new AppException(ErrorCode.AiModerationUnavailable);
            }

            if (analysis.Status != AiAnalysisStatus.Success)
            {
                throw new AppException(
                    ErrorCode.AiModerationUnavailable);
            }

            if (analysis.Findings.Count > 0)
            {
                throw new AppException(
                    ErrorCode.CommunityAiContentFlagged);
            }
        }
    }
}
