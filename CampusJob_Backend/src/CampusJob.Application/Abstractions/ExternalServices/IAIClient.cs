using CampusJob.Application.Features.Moderation.DTOs;

namespace CampusJob.Application.Abstractions.ExternalServices;

public record AiScreeningResult(double Score, string Feedback, bool Recommended);

public interface IAIClient
{
    Task<AiScreeningResult> ScreenApplicationAsync(string cvText, string jobDescription, CancellationToken cancellationToken = default);
    Task<AiModerationResult> ModerateContentAsync(string contentType,string text, CancellationToken cancellationToken = default);
}
